using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

namespace PawDefense
{
    sealed partial class BattleHud
    {
        readonly BattleDirector game;
        readonly RectTransform frame;
        readonly Text count, speed, health, coins, kills, timer, title, summary, status, bossLabel;
        readonly Image hp, bossHp;
        readonly GameObject curtain, resume, launch, pause, boss, intro;
        readonly Image[] dots;
        readonly Text instructions, nextCaption, tactic;
        readonly GameObject tactics;
        readonly Sprite rounded;
        int lastGold, lastKills, lastHp, lastWave, lastSecond, lastBreak;
        const string Cream = "FFF4D2", Wood = "4A2925", Gold = "FFD47B", Teal = "20423E";

        public BattleHud(BattleDirector director, int waveCount)
        {
            game = director;
            rounded = director.panelSprite;
            var canvas = new GameObject("Battle HUD", typeof(Canvas), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            frame = Rect(canvas.transform, "Safe area", .5f, 0, 0, 720, 1280);
            field = Box(frame, "Battlefield", .5f, 0, 0, 720, 1280, "FFFFFF00");
            field.raycastTarget = true;
            field.gameObject.AddComponent<Button>().onClick.AddListener(HideRange);
            var top = Plate(frame, "Level", 1, 0, -66, 302, 90, "91502F");
            levelName = Label(top, game.StageName, 0, 4, 39, Cream, 285);
            back = Button(frame, "Back", 1, -290, -76, 102, 94, "地图", game.ReturnHome, Teal);
            var wave = Plate(frame, "Wave counter", 1, 0, -132, 230, 54, Teal);
            count = Label(wave, "", 0, 5, 24, Cream, 218);
            pause = Button(frame, "Pause", 1, -290, -76, 102, 94, "", game.TogglePause, "965735");
            foreach (var x in new[]{-11, 11}) Box(pause.transform, "Bar", .5f, x, 2, 13, 40, Cream);
            var fast = Button(frame, "Speed", 1, -290, -190, 102, 90, "", game.ToggleSpeed, Teal);
            speed = Label(fast.transform, "", 0, 1, 34, Cream, 96);

            boss = Plate(frame, "Elite", 1, 0, -219, 386, 54, Wood).gameObject;
            bossHp = Box(boss.transform, "Enemy health", .5f, 0, 0, 364, 34, "C54C4A");
            bossLabel = Label(boss.transform, "", 0, 2, 22, Cream, 354);
            var wall = Plate(frame, "Wall", 0, 0, 167, 560, 51, Wood);
            hp = Box(wall, "Health", .5f, 0, 0, 540, 34, "63BD55");
            health = Label(wall, "", 0, 2, 23, "FFFFFF", 520);
            var dashboard = Plate(frame, "Battle statistics", 0, 0, 75, 276, 116, Teal);
            coins = Label(dashboard, "", 0, 27, 28, Gold, 246);
            occupancy = Label(dashboard, "", 0, -4, 20, Cream, 250);
            kills = Label(dashboard, "", 53, -31, 18, Cream, 126);
            timer = Label(dashboard, "", -69, -31, 18, Cream, 96);
            dots = new Image[waveCount];
            for (int i = 0; i < dots.Length; i++)
                dots[i] = Box(wave, "Wave", .5f, (i - (dots.Length - 1) / 2f) * 17, -16, 12, 6, Gold);
            status = Label(frame, "", .5f, -69, 34, Cream, 640);
            intro = Plate(frame, "Mission", .5f, 0, 42, 576, 117, Teal).gameObject;
            mission = Label(intro.transform, "", 0, 22, 31, Gold, 540);
            instructions = Label(intro.transform, "", 0, -22, 22, Cream, 548);
            tactics = Plate(frame, "Tactics", 1, 0, -208, 444, 65, Teal).gameObject;
            tactic = Label(tactics.transform, "", 0, 3, 22, Cream, 420);
            launch = Button(frame, "Start", .5f, 0, -78, 306, 94, "开始守城", game.StartRound);
            BuildBoard();

            curtain = Box(frame, "Modal shade", .5f, 0, 0, 720, 1800, "102526B8").gameObject;
            curtain.GetComponent<Image>().raycastTarget = true;
            var modal = Plate(curtain.transform, "Result", .5f, 0, 0, 592, 670, "693D2D");
            title = Label(modal, "", 0, 257, 49, Gold, 540);
            summary = Label(modal, "", 0, 180, 25, Cream, 550);
            runStats = Label(modal, "", 0, 127, 23, Gold, 550);
            history = Label(modal, "", 0, 74, 21, Cream, 554);
            resume = Button(modal, "Resume", .5f, 0, -23, 450, 92, "继续战斗", game.TogglePause);
            next = Button(modal, "Next", .5f, 0, -23, 450, 92, "", game.NextStage);
            nextCaption = Label(next.transform, "", 0, 3, 36, Cream, 422);
            restart = Button(modal, "Restart", .5f, 0, -133, 450, 92, "重新挑战", game.Restart, Teal);
            Button(modal, "Map", .5f, 0, -243, 450, 92, "返回地图", game.ReturnHome, Teal);
            save = Button(modal, "Save", .5f, 0, -133, 450, 92, "保存并返回地图", game.ReturnHome, Teal);
            abandon = Button(modal, "Abandon", .5f, 0, -243, 450, 92, "放弃本局", game.Abandon, "9F4128");
            BuildChoices();
            BuildHome(canvas.transform);
            frame.gameObject.SetActive(false);
        }

        public void Resize()
        {
            Rect area = game.Frame;
            float scale = area.width / 720;
            frame.localScale = Vector3.one * scale;
            frame.sizeDelta = area.size / scale;
            frame.anchoredPosition = area.center - new Vector2(Screen.width, Screen.height) / 2;
            var fullSize = new Vector2(Screen.width, Screen.height) / scale;
            foreach (var overlay in new[] { field.gameObject, sale, curtain, choiceShade })
            {
                var rect = (RectTransform)overlay.transform;
                rect.sizeDelta = fullSize + Vector2.one * 12;
                rect.anchoredPosition = -frame.anchoredPosition / scale;
            }
            choicePanel.anchoredPosition = frame.anchoredPosition / scale;
            ResizeHome(scale, fullSize);
            LayoutBoard();
        }

        public void Refresh(bool force)
        {
            var sim = game.Sim;
            if (force)
            {
                levelName.text = game.StageName;
                back.SetActive(!game.Started);
                restart.SetActive(sim.Lost && !game.Defending);
                nextCaption.text = game.Tutorial ? "继续故事" : "查看城镇";
                tactics.SetActive(game.Tutorial && game.Started && !game.Finished);
                next.SetActive(sim.Won);
                bool attacking = !game.Tutorial && !game.Defending;
                launch.GetComponentInChildren<Text>(true).text = attacking ? "开始攻城" : "开始守城";
                save.SetActive(game.Paused);
                abandon.SetActive(game.Paused);
                curtain.transform.GetChild(0).Find("Map").gameObject.SetActive(game.Finished);
                pause.SetActive(game.Started && !game.Finished);
                speed.text = game.Speed + "×";
                intro.SetActive(!game.Started && selected < 0);
                if (!game.CanManage) CancelGesture();
                RefreshBoard();
                RefreshChoices();
                curtain.SetActive(game.Paused || game.Finished);
                resume.SetActive(game.Paused);
                title.text = game.Paused ? "战斗暂停" : attacking ? (sim.Won ? "占领成功" : "攻城失败") : sim.Won ? "守城成功" : "城墙失守";
                summary.text = game.Tutorial ? $"{game.StageName}  ·  第 {sim.Wave} 波  ·  击退 {sim.Kills}" :
                    $"第 {sim.Wave} 波    /    击败 {sim.Kills}    /    金币 {sim.Gold}";
            }
            if (force || lastGold != sim.Gold || lastKills != sim.Kills)
            {
                lastGold = sim.Gold;
                lastKills = sim.Kills;
                if (!game.Tutorial) coins.text = "金币  " + sim.Gold;
                kills.text = (game.Tutorial ? "击退  " : "击败  ") + sim.Kills;
            }
            if (force || lastHp != sim.WallHp)
            {
                lastHp = sim.WallHp;
                Fill(hp, 540, lastHp / (float)sim.MaxHp);
                hp.color = Hex(lastHp < sim.MaxHp * .3f ? "E6503F" : "62BD55");
                health.text = $"城墙   {lastHp} / {sim.MaxHp}";
            }
            if (force || lastWave != sim.Wave)
            {
                lastWave = sim.Wave;
                count.text = $"第 {lastWave} / {sim.TotalWaves} 波";
                for (int i = 0; i < dots.Length; i++)
                {
                    dots[i].gameObject.SetActive(i < sim.TotalWaves);
                    dots[i].rectTransform.anchoredPosition = new Vector2((i - (sim.TotalWaves - 1) / 2f) * 17, -16);
                    dots[i].color = Hex(i < sim.Wave ? Gold : "53736B");
                }
                if (game.Tutorial)
                    tactic.text = sim.StageId == "granary" ? (sim.Wave == 1 ? "他们绕过集市，直奔粮仓！" : "左侧木板被拆了！守住村门") :
                        sim.Wave == 1 ? "吞麦豆成群来袭  ·  火球打群" : sim.Wave == 2 ? "闪尾梭会冲刺  ·  哨音减速" : "扣盖虫缩壳减伤，开盖后再打";
            }
            int sec = sim.TimeMs / 1000;
            if (force || lastSecond != sec)
            {
                lastSecond = sec;
                timer.text = $"{sec/60:00}:{sec%60:00}";
            }
            int wait = sim.AwaitingChoice ? 0 : (sim.BreakMs + 999) / 1000;
            if (force || wait != lastBreak)
            {
                lastBreak = wait;
                status.text = wait == 0 ? "" : $"第 {sim.Wave} 波完成！  {wait}";
                status.raycastTarget = wait > 0;
            }
            Mob elite = null;
            foreach (var m in sim.Mobs)
                if (m.Kind == "guard" || m.Kind == "chief") { elite = m; break; }
            boss.SetActive(elite != null);
            if (elite == null) return;
            Fill(bossHp, 364, elite.Hp / (float)elite.MaxHp);
            bossLabel.text = elite.Kind == "guard" ? "精英卫士" : "橡果巨兽";
        }

        static void Fill(Image image, float width, float ratio)
        {
            var rect = image.rectTransform;
            rect.sizeDelta = new Vector2(width * ratio, rect.sizeDelta.y);
            rect.anchoredPosition = new Vector2(width * (ratio - 1) * .5f, 0);
        }

        static Color Hex(string color)
        {
            ColorUtility.TryParseHtmlString("#" + color, out var c);
            return c;
        }

        static RectTransform Rect(Transform parent, string name, float anchor, float x, float y, float w, float h)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, anchor);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        Image Box(Transform parent, string name, float anchor, float x, float y, float w, float h, string color)
        {
            var image = Rect(parent, name, anchor, x, y, w, h).gameObject.AddComponent<Image>();
            image.sprite = rounded;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = .27f;
            image.color = Hex(color);
            image.raycastTarget = false;
            return image;
        }

        RectTransform Plate(Transform parent, string name, float anchor, float x, float y, float w, float h, string fill)
        {
            var baseRect = Box(parent, name, anchor, x, y, w, h, Wood).rectTransform;
            baseRect.GetComponent<Image>().raycastTarget = true;
            Box(baseRect, "Bevel", .5f, 0, 3, w - 6, h - 9, Gold);
            Box(baseRect, "Face", .5f, 0, 3, w - 14, h - 17, fill);
            return baseRect;
        }

        Text Label(Transform parent, string text, float x, float y, int size, string color, float width)
        {
            var label = Rect(parent, "Label", .5f, x, y, width, size * 2).gameObject.AddComponent<Text>();
            label.font = game.font;
            label.alignment = TextAnchor.MiddleCenter;
            label.fontSize = size;
            label.color = Hex(color);
            label.raycastTarget = false;
            label.text = text;
            var shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectDistance = new Vector2(0, -2);
            shadow.effectColor = new Color(0.15f, .04f, .03f, .7f);
            return label;
        }

        GameObject Button(Transform parent, string name, float anchor, float x, float y, float w, float h, string caption, UnityAction click, string color = "E37921")
        {
            var bg = Plate(parent, name, anchor, x, y, w, h, color);
            var button = bg.gameObject.AddComponent<Button>();
            bg.GetComponent<Image>().raycastTarget = true;
            button.targetGraphic = bg.GetChild(1).GetComponent<Image>();
            button.onClick.AddListener(click);
            if (caption.Length > 0) Label(bg, caption, 0, 3, 36, Cream, w - 24);
            return bg.gameObject;
        }
    }
}
