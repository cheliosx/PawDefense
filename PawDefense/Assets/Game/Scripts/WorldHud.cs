using UnityEngine;
using UnityEngine.UI;

namespace PawDefense
{
    sealed partial class BattleHud
    {
        const string Danger = "BD3928", OpenRoad = "B45618", Friendly = "11645B";
        RectTransform atlas, town, mapSurface, townPanel;
        Text treasury, territory, objective, townTitle, region, owner, resources, dispatch, context, action, wallet;
        readonly Text[] tags = new Text[31], hire = new Text[2];
        readonly Image[] pins = new Image[31];
        RawImage postcard;
        GameObject postcardPlate;
        WorldLandscape landscape;
        WorldMapInput gestures;
        Vector2 pan;
        float zoom = 1;
        int lastClock = -1;
        AudioClip alarm;
        static readonly Vector3 Center = new Vector3(200, 0, -60);

        void BuildWorld(Transform canvas)
        {
            atlas = Rect(canvas, "World", .5f, 0, 0, 720, 1280);
            var surface = Box(atlas, "Surface", .5f, 0, 0, 720, 1280, "FFFFFF00");
            surface.raycastTarget = true;
            mapSurface = surface.rectTransform;
            gestures = surface.gameObject.AddComponent<WorldMapInput>();
            gestures.hud = this;
            for (int i = 1; i <= 30; i++)
            {
                pins[i] = Box(atlas, "City " + i, .5f, 0, 0, 60, 34, Teal);
                pins[i].pixelsPerUnitMultiplier = .8f;
                tags[i] = Label(pins[i].transform, "", 0, 1, 21, Cream, 140);
            }
            var ledger = Plate(atlas, "Ledger", 1, -105, -66, 474, 106, Teal);
            territory = Label(ledger, "", 0, 23, 27, Cream, 440);
            treasury = Label(ledger, "", 0, -16, 22, Gold, 440);
            SmallButton(atlas, "Home", 0, -277, 69, 138, 86, "首页", game.TitleScreen, Wood);
            objective = SmallButton(atlas, "Objective", 0, 0, 69, 408, 86, "", Follow, Friendly, 24);
            SmallButton(atlas, "Fit", 0, 277, 69, 138, 86, "全图", Overview, Teal);
            atlas.gameObject.SetActive(false);

            town = Rect(canvas, "Town", .5f, 0, 0, 720, 1280);
            var plaque = Plate(town, "Name", 1, 0, -162, 456, 123, Teal);
            region = Label(plaque, "", 0, 32, 21, Gold, 414);
            townTitle = Label(plaque, "", 0, -14, 42, Cream, 410);
            townPanel = Plate(town, "Details", 0, 0, 282, 676, 526, "57352A");
            owner = Label(townPanel, "", 0, 208, 30, Gold, 616);
            wallet = Label(townPanel, "", 0, 159, 23, Cream, 620);
            var letterBox = Box(townPanel, "Letter", .5f, 0, 74, 606, 102, "38231F");
            dispatch = Label(letterBox.transform, "", 0, 1, 25, Cream, 578);
            dispatch.rectTransform.sizeDelta = new Vector2(578, 93);
            resources = Label(townPanel, "", 0, -9, 22, Gold, 614);
            context = Label(townPanel, "", 0, -54, 21, Cream, 612);
            for (int i = 0; i < 2; i++)
            {
                int n = i;
                hire[i] = SmallButton(townPanel, "Recruit " + i, .5f, i == 0 ? -151 : 151, -61, 294, 78,
                    "", () => game.Recruit(WorldData.Get(game.City).recruits[n]), Friendly, 22);
            }
            SmallButton(townPanel, "Leave", .5f, -151, -176, 280, 98, "离开城镇", game.LeaveTown, Teal, 31);
            action = SmallButton(townPanel, "Action", .5f, 151, -176, 280, 98, "", TownAction, OpenRoad, 30);
            // Town prototype illustration: shown in place of the small 3D diorama when
            // a town is opened, sitting between the name plaque and the details panel.
            var card = Plate(town, "Postcard", 1, 0, -463, 664, 462, Teal);
            var art = Rect(card, "Art", .5f, 0, 2, 632, 426).gameObject.AddComponent<RawImage>();
            art.raycastTarget = false;
            postcard = art;
            postcardPlate = card.gameObject;
            postcardPlate.SetActive(false);
            town.gameObject.SetActive(false);
        }

        void HideWorld()
        {
            atlas.gameObject.SetActive(false);
            town.gameObject.SetActive(false);
            story.gameObject.SetActive(false);
            if (landscape != null) landscape.Root.SetActive(false);
        }

        void OpenWorldView(bool visiting)
        {
            CloseWindow();
            home.gameObject.SetActive(false);
            frame.gameObject.SetActive(false);
            story.gameObject.SetActive(false);
            atlas.gameObject.SetActive(!visiting);
            town.gameObject.SetActive(visiting);
            if (landscape == null) landscape = new WorldLandscape(game.paint);
            landscape.Root.SetActive(true);
            landscape.Refresh(game.World);
            lastClock = -1;
            FrameWorld();
        }

        // Entering the map frames the town that matters right now instead of the whole
        // atlas; the 全图 button still returns to the full overview.
        const float OpeningZoom = 2.1f;
        int OpeningFocus()
        {
            var w = game.World;
            if (game.Book.Run != null) return game.RunCity;
            if (w.alert > 0) return w.alert;
            if (game.Book.Progress.story != StoryBeat.Atlas) return 1;
            int best = 1;
            for (int i = 2; i <= 30; i++) if (w.Owns(i) && i > best) best = i;
            return best;
        }

        public void ShowWorld(bool reset)
        {
            if (reset) { pan = Vector2.zero; zoom = OpeningZoom; }
            OpenWorldView(false);
            if (reset)
            {
                Vector3 focus = landscape.Point(OpeningFocus()) - Center;
                pan = new Vector2(focus.x, focus.z);
                FrameWorld();
            }
            territory.text = $"存档 {game.Slot:00}   ·   喵星球   {game.World.Count} / 30 城";
            TickClock();
        }

        void Overview()
        {
            zoom = 1;
            pan = Vector2.zero;
            FrameWorld();
        }

        void Follow()
        {
            if (game.Book.Run != null) game.ContinueRun();
            else if (game.World.alert > 0) game.Visit(game.World.alert);
            else if (game.Book.Progress.story != StoryBeat.Atlas) game.Visit(1);
            else
            {
                for (int id = 2; id <= 30; id++)
                    if (game.World.CanAttack(id)) { game.Visit(id); return; }
                game.Visit(1);
            }
        }

        // Work in the camera's projected ground plane so that the pinch midpoint stays fixed.
        float FullWidth => Mathf.Max(35, 48 * 720 / (frame.sizeDelta.y - 274));
        float Width => FullWidth / zoom;
        const float Tilt = 55;
        static readonly float Slope = Mathf.Sin(Tilt * Mathf.Deg2Rad);

        internal void MoveMap(Vector2 before, Vector2 after, float factor)
        {
            if (!atlas.gameObject.activeSelf || Blocked) return;
            Vector2 center = game.Frame.center;
            float old = Width;
            zoom = Mathf.Clamp(zoom * factor, 1, FullWidth / 5.4f);
            Vector2 delta = ((before - center) * old - (after - center) * Width) / game.Frame.width;
            pan += new Vector2(delta.x, delta.y / Slope);
            FrameWorld();
        }

        void FrameWorld()
        {
            var cam = game.battleCamera;
            cam.orthographic = true;
            cam.aspect = (float)Screen.width / Screen.height;
            cam.farClipPlane = 150;
            bool visiting = game.City != 0;
            float units = (visiting ? 6.1f : Width) / game.Frame.width;
            cam.orthographicSize = units * Screen.height * .5f;
            cam.transform.rotation = Quaternion.Euler(visiting ? 32 : Tilt, 0, 0);
            float xLimit = (FullWidth - Width) * .5f;
            float zLimit = 29 * (1 - 1 / zoom);
            pan = new Vector2(Mathf.Clamp(pan.x, -xLimit, xLimit), Mathf.Clamp(pan.y, -zLimit, zLimit));
            Vector3 focus = visiting ? landscape.Point(game.City) + Vector3.up * .76f : Center + new Vector3(pan.x, 0, pan.y);
            Vector2 offset = game.Frame.center - new Vector2(Screen.width, Screen.height) * .5f;
            if (visiting) offset.y += frame.localScale.x * 154;
            cam.transform.position = focus - cam.transform.forward * 58 - (cam.transform.right * offset.x + cam.transform.up * offset.y) * units;
            if (!visiting) PositionPins();
        }

        Vector2 Project(int city) => game.battleCamera.WorldToScreenPoint(landscape.Point(city));

        void PositionPins()
        {
            var w = game.World;
            float scale = frame.localScale.x;
            for (int i = 1; i <= 30; i++)
            {
                bool warning = w.alert == i;
                bool named = zoom > 1.62f || i == 1 || warning || w.CanAttack(i);
                var pin = pins[i].rectTransform;
                Vector2 pt = (Project(i) - game.Frame.center) / scale;
                float width = warning ? 155 : named ? 128 : 49;
                float height = warning ? 46 : named ? 39 : 32;
                pt.y -= 720 / Width * 1.04f + 8;
                bool visible = Mathf.Abs(pt.x) < 370 && Mathf.Abs(pt.y) < frame.sizeDelta.y / 2 - 42;
                pin.gameObject.SetActive(visible);
                if (!visible) continue;
                pt.x = Mathf.Clamp(pt.x, width / 2 - 354, 354 - width / 2);
                pin.anchoredPosition = pt;
                pin.sizeDelta = new Vector2(width, height);
                pins[i].color = Hex(warning ? Danger : w.Owns(i) ? Friendly : w.CanAttack(i) ? OpenRoad : "3B2F38E8");
                tags[i].color = Hex(warning || named || w.Owns(i) ? "FFFFFF" : "FFE6C0");
                tags[i].text = warning ? AlertText() : named ? $"{i:00} {WorldData.Get(i).name}" : i.ToString("00");
                if (warning && pin.GetSiblingIndex() != pins.Length - 1) pin.SetSiblingIndex(pins.Length - 1);
            }
        }

        internal void TapMap(Vector2 screen)
        {
            if (!atlas.gameObject.activeSelf || Blocked) return;
            int target = 0;
            float best = Mathf.Max(frame.localScale.x * 41, game.Frame.width * 1.48f / Width);
            for (int i = 1; i <= 30; i++)
            {
                if (pins[i].gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint(pins[i].rectTransform, screen, null))
                { target = i; break; }
                float d = Vector2.Distance(Project(i) + Vector2.up * (game.Frame.width * .46f / Width), screen);
                if (d < best) { best = d; target = i; }
            }
            if (target != 0) game.Visit(target);
        }

        string AlertText() => game.Book.Run != null ? "!  守城中" : $"!  遇袭 {game.SecondsLeft}秒";
        string Wallet() => $"金币 {game.World.gold}    粮 {game.World.food}    木 {game.World.wood}";

        public void TickClock()
        {
            int sec = game.SecondsLeft;
            if (sec == lastClock) return;
            lastClock = sec;
            var w = game.World;
            var run = game.Book.Run;
            if (atlas.gameObject.activeSelf)
            {
                bool introStory = game.Book.Progress.story != StoryBeat.Atlas;
                treasury.text = introStory ? "拖动查看地图  ·  双指缩放" : Wallet();
                objective.text = run != null ? $"继续战斗  ·  {WorldData.Get(game.RunCity).name}  第{run.nextWave}波" :
                    w.alert != 0 ? $"！{WorldData.Get(w.alert).name}遇袭  ·  应战 {sec}秒" : introStory ? "前往喵村  ·  继续序章  ›" :
                    w.Count == 30 ? "全境收复  ·  返回喵村" : "查看可挑战城镇  ›";
                objective.transform.parent.GetChild(1).GetComponent<Image>().color = Hex(w.alert != 0 ? Danger : OpenRoad);
                if (w.alert != 0) tags[w.alert].text = AlertText();
            }
            if (town.gameObject.activeSelf && w.alert != 0 && run == null)
            {
                owner.text = $"！{WorldData.Get(w.alert).name}遇袭  ·  {sec}秒后失守";
                owner.color = Hex("FF9375");
            }
        }

        public void WorldChanged(int previous)
        {
            if (game.World.alert > 0)
            {
                if (!alarm) alarm = Resources.Load<AudioClip>("Prologue/Bell");
                if (alarm) game.pop.PlayOneShot(alarm, .85f);
            }
            if (game.City != 0) ShowTown();
            else ShowWorld(false);
            if (previous != 0 && !game.World.Owns(previous))
                Dialog("城镇失守", WorldData.Get(previous).name + "已被怪物占领。\n沿道路重新挑战即可夺回。", "知道了", null, false);
        }

        string RouteHint(TownDef city)
        {
            if (game.Book.Progress.story != StoryBeat.Atlas) return "先到喵村完成序章";
            if (city.id == 30) return "需要占领其余 29 座城镇";
            var names = System.Array.ConvertAll(city.parents, id => WorldData.Get(id).name);
            return "先占领" + string.Join(city.id == 21 ? "和" : "或", names);
        }

        string Army(int city, bool defense)
        {
            var stage = game.Data.FindStage(WorldData.StageId(city, defense));
            int bean = 0, dart = 0, lid = 0;
            foreach (var wave in stage.waves)
                foreach (var group in wave.groups)
                    switch (group.enemyId)
                    {
                        case "bean": bean += group.count; break;
                        case "dart": dart += group.count; break;
                        case "lid": lid += group.count; break;
                    }
            return (defense ? "来袭队伍" : "装罐星团守军") + $"  ·  {stage.waves.Length} 波\n吞麦豆 {bean}    闪尾梭 {dart}    扣盖虫 {lid}";
        }

        public void ShowTown(string message = null)
        {
            OpenWorldView(true);
            int id = game.City;
            var city = WorldData.Get(id);
            var w = game.World;
            bool owned = w.Owns(id), underAttack = w.alert == id;
            bool prologue = game.Book.Progress.story != StoryBeat.Atlas;
            bool active = game.Book.Run != null;
            region.text = $"{city.region}  ·  {city.landmark}";
            townTitle.text = $"{id:00}   {city.name}";
            var concept = Resources.Load<Texture2D>("Towns/town-" + id.ToString("00"));
            if (postcardPlate != null)
            {
                postcardPlate.SetActive(concept != null);
                postcard.texture = concept;
            }
            owner.color = Hex(Gold);
            owner.text = owned ? "我方领地" : w.Ever(id) ? "已失守  ·  怪物占领" : "怪物占领";
            wallet.text = prologue ? "喵村序章  ·  完成后开放远征和招募" : Wallet() + $"    伙伴 {game.Book.Progress.heroIds.Length + w.recruits.Length}";
            dispatch.text = !owned || underAttack ? Army(id, underAttack) : message ?? (id == 1 && prologue ? "灯芯邮局的信已经装好。\n阿橘在村口等你。" : city.letter);
            string goods = city.product + (city.food ? "  ·  粮 2" : "  ·  木 2");
            resources.text = owned ? $"特产  ·  {goods}    城税 8 金" : $"城内物资  ·  {goods}    " + (w.Ever(id) ? "夺回赏金 60" : $"首占赏金 {100 + city.bonus} 金");
            bool hiring = owned && !prologue && !active && !underAttack;
            resources.rectTransform.anchoredPosition = new Vector2(0, hiring ? 1 : -9);
            context.gameObject.SetActive(!hiring);
            context.text = active ? "当前有战斗未结束，请先继续战斗" : underAttack ? "倒计时内进入应战，守住这座城镇" :
                owned ? "点击下方按钮继续旅程" : w.CanAttack(id) ? "道路已通  ·  挑战胜利后占领此城" : w.alert != 0 ? "请先处理来袭的怪物" : RouteHint(city);
            for (int i = 0; i < hire.Length; i++)
            {
                hire[i].transform.parent.gameObject.SetActive(hiring);
                if (!hiring) continue;
                int breed = city.recruits[i];
                int count = 0;
                foreach (int b in w.recruits) if (b == breed) count++;
                hire[i].text = $"招募{WorldData.Breed(breed)} {WorldData.Price(breed)}金" + (count > 0 ? $" ({count})" : "");
                hire[i].resizeTextForBestFit = true;
                hire[i].resizeTextMaxSize = 22;
                hire[i].resizeTextMinSize = 15;
            }
            action.text = active ? "继续战斗" : underAttack ? "立即应战" : w.alert != 0 ? "前往救援" : id == 1 ?
                (prologue ? game.Book.Progress.Tutorial != null ? "前往布防" : "喵村序章" : "重看故事") :
                owned ? "城镇来信" : !w.CanAttack(id) ? "道路未通" : w.Ever(id) ? "夺回城镇" : "挑战城镇";
            var button = action.transform.parent.GetComponent<Button>();
            button.interactable = active || w.alert != 0 || owned || w.CanAttack(id);
            button.targetGraphic.color = Hex(w.alert != 0 ? Danger : button.interactable ? OpenRoad : "525761");
            TickClock();
        }

        void TownAction()
        {
            if (game.Saving || Blocked) return;
            var w = game.World;
            if (game.Book.Run != null) game.ContinueRun();
            else if (w.alert != 0 && w.alert != game.City) game.Visit(w.alert);
            else if (game.City == 1)
            {
                if (game.Book.Progress.story == StoryBeat.Atlas) ShowStory(StoryBeat.Map, true);
                else game.Journey();
            }
            else if (w.Owns(game.City) && w.alert == 0)
            {
                var city = WorldData.Get(game.City);
                Dialog(city.name + "来信", city.letter, "收好", null, false);
            }
            else game.Challenge();
        }
    }
}
