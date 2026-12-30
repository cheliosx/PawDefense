using System;
using System.Collections.Generic;

namespace PawDefense
{
    [Serializable]
    public class SkillDef
    {
        public string id, name, requiresPet, effect;
        public int value, maxStacks;
    }

    public partial class BattleSim
    {
        readonly SkillDef[] skills;
        readonly int[] choiceAfter;
        readonly List<SkillDef> choices = new List<SkillDef>(3);
        readonly List<SkillDef> picked = new List<SkillDef>(4);
        int choiceState, volleyEvery, blastBonus, frostBonus, markBonus, powerBonus, haste;
        string markPet;

        public bool AwaitingChoice => choices.Count != 0;
        public int ChoiceCount => choiceAfter.Length;
        public IReadOnlyList<SkillDef> Choices => choices;
        public IReadOnlyList<SkillDef> Picked => picked;
        public int MergeCount { get; private set; }
        public int MergeGold { get; private set; }
        public int DamageBonusPermille => UpgradeLevel * rules.upgradeDamagePermille + powerBonus;

        void ValidateSkills(Dictionary<string, PetDef> pets)
        {
            int previous = 0;
            foreach (int wave in choiceAfter)
            {
                if (wave <= previous || wave >= TotalWaves) throw new ArgumentException("Invalid choice wave: " + wave);
                previous = wave;
            }
            var ids = new HashSet<string>();
            foreach (var skill in skills)
            {
                if (string.IsNullOrEmpty(skill.id) || !ids.Add(skill.id) || skill.value <= 0 || skill.maxStacks <= 0 ||
                    (!string.IsNullOrEmpty(skill.requiresPet) && !pets.ContainsKey(skill.requiresPet)))
                    throw new ArgumentException("Invalid blessing: " + skill.id);
            }
        }

        bool HasPet(string id)
        {
            if (string.IsNullOrEmpty(id)) return true;
            foreach (var slot in board) if (slot.Pet != null && slot.Pet.id == id) return true;
            return false;
        }

        public int Stacks(SkillDef skill)
        {
            int count = 0;
            foreach (var card in picked) if (card.id == skill.id) count++;
            return count;
        }

        int Roll(int count)
        {
            const int period = int.MaxValue - 1;
            int value;
            do { value = NextRandom(ref choiceState); } while (value > period - period % count);
            return value % count;
        }

        bool CanOffer(SkillDef skill) => HasPet(skill.requiresPet) && Stacks(skill) < skill.maxStacks &&
            (skill.effect != "healWall" || WallHp < MaxHp);

        void OfferChoices()
        {
            var pool = new List<SkillDef>(skills.Length);
            int general = 0;
            foreach (var skill in skills)
            {
                if (!CanOffer(skill)) continue;
                if (string.IsNullOrEmpty(skill.requiresPet)) general++;
                pool.Add(skill);
            }
            if (pool.Count < 3 || general == 0) throw new InvalidOperationException("Insufficient blessings at wave " + Wave);

            // Reserve a general card first. For the two remaining draws pet cards weigh twice as much.
            for (int draw = 0; draw < 3; draw++)
            {
                int roll = Roll(draw == 0 ? general : 2 * pool.Count - general);
                for (int i = 0; i < pool.Count; i++)
                {
                    bool any = string.IsNullOrEmpty(pool[i].requiresPet);
                    roll -= any ? 1 : draw == 0 ? 0 : 2;
                    if (roll >= 0) continue;
                    if (any) general--;
                    choices.Add(pool[i]);
                    pool.RemoveAt(i);
                    break;
                }
            }
            for (int i = choices.Count - 1; i > 0; i--)
            {
                int j = Roll(i + 1);
                var temp = choices[i];
                choices[i] = choices[j];
                choices[j] = temp;
            }
        }

        public bool Choose(string id)
        {
            var skill = choices.Find(c => c.id == id);
            if (skill == null) return false;
            AddPicked(skill, grantInstant: true);
            choices.Clear();
            return true;
        }

        // The checkpoint already includes immediate rewards in its gold and wall HP.
        void AddPicked(SkillDef skill, bool grantInstant)
        {
            int value = skill.value;
            switch (skill.effect)
            {
                case "extraShotEveryN": volleyEvery = value; break;
                case "radiusAddCm": blastBonus += value; break;
                case "slowAddMs": frostBonus += value; break;
                case "damageVsSlowPermille": markBonus += value; markPet = skill.requiresPet; break;
                case "goldPerMerge": MergeGold += value; break;
                case "damageAddPermille": powerBonus += value; break;
                case "attackSpeedAddPermille": haste += value; break;
                case "healWall": if (grantInstant) WallHp = Math.Min(MaxHp, WallHp + value); break;
                case "grantGold": if (grantInstant) Gold += value; break;
                default: throw new InvalidOperationException("Unknown blessing effect: " + skill.effect);
            }
            picked.Add(skill);
        }

        int IntervalMs(PetDef pet)
        {
            long divisor = (1000L + haste) * TickMs;
            return (int)((pet.intervalMs * 1000L + divisor - 1) / divisor) * TickMs;
        }
    }
}
