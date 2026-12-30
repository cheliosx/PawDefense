using System;
using System.IO;
using UnityEngine;

namespace PawDefense
{
    [Serializable]
    public sealed class WorldState
    {
        const int LastCity = 30, AllCities = (1 << LastCity) - 1;
        const int IntervalMs = 180000, WarningMs = 60000;

        // Bit zero is the village. Losing a city never clears its first-capture flag.
        [SerializeField] int owned = 1, captured = 1, lastTarget;
        [SerializeField] bool opened;
        public int gold, food, wood, alert, remainingMs = IntervalMs;
        public int[] recruits = Array.Empty<int>();

        static int Bit(int id) => 1 << (id - 1);
        static bool Has(int mask, int id) => id >= 1 && id <= LastCity && (mask & Bit(id)) != 0;
        public bool Owns(int id) => Has(owned, id);
        public bool Ever(int id) => Has(captured, id);
        public int Count
        {
            get
            {
                int count = 0;
                for (int bits = owned; bits != 0; bits &= bits - 1) count++;
                return count;
            }
        }

        static bool Reachable(int mask, int id)
        {
            if (id == 21) return Has(mask, 15) && Has(mask, 20);
            if (id == LastCity) return (mask & (Bit(LastCity) - 1)) == Bit(LastCity) - 1;
            foreach (int parent in WorldData.Get(id).parents)
                if (Has(mask, parent)) return true;
            return false;
        }

        public bool CanAttack(int id) => opened && alert == 0 && id > 1 && id <= LastCity &&
            !Owns(id) && Reachable(owned, id);

        internal void Open()
        {
            if (opened) throw new InvalidOperationException();
            opened = true;
            gold = 400;
            food = wood = 10;
        }

        internal void Recruit(int city, int breed)
        {
            if (!opened || !Owns(city) || Array.IndexOf(WorldData.Get(city).recruits, breed) < 0)
                throw new InvalidOperationException();
            int price = WorldData.Price(breed);
            if (price <= 0 || price > gold) throw new InvalidOperationException();
            Array.Resize(ref recruits, recruits.Length + 1);
            recruits[recruits.Length - 1] = breed;
            gold -= price;
        }

        internal void Elapse(int ms)
        {
            // Only foreground world time is supplied. Carry overshoot across event boundaries.
            while (owned != 1 && ms >= remainingMs)
            {
                ms -= remainingMs;
                if (alert != 0)
                {
                    EndAlert(false);
                    continue;
                }
                do { lastTarget = lastTarget < 2 || lastTarget == LastCity ? 2 : lastTarget + 1; }
                while (!Owns(lastTarget));
                alert = lastTarget;
                remainingMs = WarningMs;
            }
            if (owned != 1) remainingMs -= ms;
        }

        void EndAlert(bool defended)
        {
            if (!defended) owned &= ~Bit(alert);
            alert = 0;
            remainingMs = IntervalMs;
        }

        internal void Settle(int city, bool defense, bool won)
        {
            if (defense)
            {
                if (city <= 1 || city != alert || !Owns(city)) throw new InvalidOperationException();
                if (won) Produce(90);
                EndAlert(won);
                return;
            }
            if (!CanAttack(city)) throw new InvalidOperationException();
            if (!won) return;
            // The world is locked during battle: production uses the pre-capture holdings.
            if (Ever(city)) gold = checked(gold + 60);
            else Produce(100 + WorldData.Get(city).bonus);
            owned |= Bit(city);
            captured |= Bit(city);
        }

        void Produce(int bounty)
        {
            int grain = 0, lumber = 0;
            for (int id = 1; id <= LastCity; id++)
            {
                if (!Owns(id)) continue;
                if (WorldData.Get(id).food) grain += 2;
                else lumber += 2;
            }
            gold = checked(gold + bounty + Math.Min(120, Count * 8));
            food = Math.Min(100, food + Math.Min(20, grain));
            wood = Math.Min(100, wood + Math.Min(20, lumber));
        }

        internal void Validate(bool atlas)
        {
            if (opened != atlas || !Owns(1) || (owned & ~captured) != 0 || (captured & ~AllCities) != 0 ||
                gold < 0 || food < 0 || food > 100 || wood < 0 || wood > 100 || recruits == null ||
                (lastTarget != 0 && (lastTarget == 1 || !Ever(lastTarget))) ||
                (alert != 0 && (alert != lastTarget || !Owns(alert))) || remainingMs <= 0 ||
                remainingMs > (alert == 0 ? IntervalMs : WarningMs) || (owned == 1 && remainingMs != IntervalMs))
                throw new InvalidDataException();
            if (!opened && (captured != 1 || recruits.Length != 0 || gold != 0 || food != 0 || wood != 0))
                throw new InvalidDataException();

            // A downstream city or a recruit can survive the loss of its original prerequisite.
            for (int id = 2; id <= LastCity; id++)
                if (Ever(id) && !Reachable(captured, id)) throw new InvalidDataException();
            foreach (int breed in recruits)
            {
                bool available = false;
                for (int id = 1; id <= LastCity && !available; id++)
                    available = Ever(id) && Array.IndexOf(WorldData.Get(id).recruits, breed) >= 0;
                if (!available) throw new InvalidDataException();
            }
        }
    }
}
