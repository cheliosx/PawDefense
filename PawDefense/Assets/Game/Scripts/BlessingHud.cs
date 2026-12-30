using UnityEngine;
using UnityEngine.UI;

namespace PawDefense
{
    sealed partial class BattleHud
    {
        sealed class Card
        {
            public RawImage icon;
            public Image face;
            public Text name, effect, tag;
        }

        readonly Card[] cards = new Card[3];
        GameObject choiceShade;
        RectTransform choicePanel;
        Text choiceProgress, runStats, history;

        void BuildChoices()
        {
            choiceShade = Box(frame, "Blessings", .5f, 0, 0, 720, 1280, "092027C9").gameObject;
            choiceShade.GetComponent<Image>().raycastTarget = true;
            choicePanel = Plate(choiceShade.transform, "Choose", .5f, 0, 0, 642, 730, "AA6032");
            var banner = Plate(choicePanel, "Banner", .5f, 0, 345, 430, 110, "FFCA73");
            Label(banner, "挑选祝福", 0, 3, 46, Wood, 320);
            foreach (int x in new[] { -162, 162 }) Label(banner, "★", x, 3, 26, "A55020", 46);
            choiceProgress = Label(choicePanel, "", 0, 249, 24, Cream, 588);
            for (int i = 0; i < cards.Length; i++)
            {
                int index = i;
                var button = Button(choicePanel, "Card " + (i + 1), .5f, 0, 124 - i * 172, 584, 157,
                    "", () => game.PickBlessing(index));
                var card = cards[i] = new Card();
                card.face = button.transform.GetChild(1).GetComponent<Image>();
                card.icon = Rect(button.transform, "Icon", .5f, -202, 2, 140, 140).gameObject.AddComponent<RawImage>();
                card.icon.texture = game.blessingIcons;
                card.icon.raycastTarget = false;
                card.name = Label(button.transform, "", -15, 29, 35, Wood, 218);
                card.name.alignment = TextAnchor.MiddleLeft;
                var tag = Box(button.transform, "Type", .5f, 177, 29, 147, 39, Teal);
                card.tag = Label(tag.transform, "", 0, 1, 20, Cream, 143);
                card.effect = Label(button.transform, "", 70, -24, 24, Wood, 388);
                card.effect.alignment = TextAnchor.MiddleLeft;
            }
            Label(choicePanel, "战斗已暂停  ·  选择一项继续", 0, -325, 23, Cream, 560);
            Button(choiceShade.transform, "Map", .5f, 0, -440, 346, 90, "保存并返回", game.ReturnHome, Teal);
        }

        void RefreshChoices()
        {
            var sim = game.Sim;
            choiceShade.SetActive(sim.AwaitingChoice);
            if (game.Paused || game.Finished)
            {
                int seconds = sim.TimeMs / 1000;
                runStats.text = $"用时 {seconds / 60:00}:{seconds % 60:00}    合成 {sim.MergeCount} 次    祝福 {sim.Picked.Count} 项";
                history.text = sim.Picked.Count == 0 ? "暂无祝福" : "";
                if (game.Tutorial)
                {
                    runStats.text = $"用时 {seconds / 60:00}:{seconds % 60:00}    合成 {sim.MergeCount} 次";
                    history.text = sim.Lost ? "重新挑战，不会跳过这场战斗" : sim.StageId == "granary" ? "守住粮仓，别伤害他们" :
                        sim.Won ? "火苗和哨子正式入队！" : "临时伙伴  ·  守住村门后入队";
                }
                if (!game.Tutorial && game.Finished)
                    history.text = sim.Won ? $"国库 +{game.Earned} 金" : game.Defending ? "城镇已失守，可沿路线夺回" : "整备后可再战";
                else foreach (var skill in sim.Picked)
                    history.text += (history.text.Length == 0 ? "" : " · ") + skill.name;
            }
            if (!sim.AwaitingChoice) return;
            choiceProgress.text = $"第 {sim.Wave} 波完成！    祝福  {sim.Picked.Count + 1} / {sim.ChoiceCount}";
            for (int i = 0; i < cards.Length; i++) BindCard(cards[i], sim.Choices[i]);
        }

        void BindCard(Card card, SkillDef skill)
        {
            int tile;
            string description, tag;
            int v = skill.value;
            switch (skill.effect)
            {
                case "extraShotEveryN": tile = 0; tag = "猎猫专属"; description = $"每普攻 {v} 次，额外射出 1 箭"; break;
                case "radiusAddCm": tile = 1; tag = "赤狐专属"; description = $"火球溅射半径增加 {v} 厘米"; break;
                case "slowAddMs": tile = 2; tag = "哨子专属"; description = $"哨音减速延长 {v / 1000f:0.##} 秒"; break;
                case "damageVsSlowPermille": tile = 3; tag = "哨子在场"; description = $"减速中的敌人受到伤害 +{v / 10}%"; break;
                case "goldPerMerge": tile = 4; tag = "合成"; description = $"每次成功合成返还 {v} 金"; break;
                case "damageAddPermille": tile = 5; tag = "全队"; description = $"所有萌宠的伤害 +{v / 10}%"; break;
                case "attackSpeedAddPermille": tile = 6; tag = "全队"; description = $"所有萌宠的攻速 +{v / 10}%"; break;
                case "healWall": tile = 7; tag = "立即生效"; description = $"城墙恢复 {Mathf.Min(v, game.Sim.MaxHp - game.Sim.WallHp)} 点耐久"; break;
                case "grantGold": tile = 8; tag = "立即生效"; description = $"立即获得 {v} 金"; break;
                default: throw new System.ArgumentException(skill.effect);
            }
            if (tag == "全队") tag += $" {game.Sim.Stacks(skill) + 1}/{skill.maxStacks}";
            card.name.text = skill.name;
            card.effect.text = description;
            card.tag.text = tag;
            card.icon.uvRect = new Rect(tile % 3 / 3f, (2 - tile / 3) / 3f, 1f / 3, 1f / 3);
            card.face.color = Hex(tile == 2 || tile == 3 ? "B4E6FB" : tile == 4 || tile >= 6 ? "CDECA0" : "FFE6B3");
        }
    }
}
