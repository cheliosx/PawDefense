using UnityEngine;
using UnityEngine.UI;

namespace PawDefense
{
    sealed partial class BattleHud
    {
        RectTransform story, routes, letter, villageTitle;
        RawImage scene, inset, speaker;
        Text chapter, speakerName, words, cue;
        GameObject skipButton, rewind;
        StoryBeat page;
        string text;
        float elapsed;
        bool replay;
        AudioClip bell;

        void BuildStory(Transform canvas)
        {
            story = Rect(canvas, "Story", .5f, 0, 0, 720, 1280);
            scene = Rect(story, "Illustration", .5f, 0, 0, 720, 1280).gameObject.AddComponent<RawImage>();
            scene.gameObject.AddComponent<Button>().onClick.AddListener(ReadLine);
            inset = Rect(story, "Village", .5f, 0, 0, 720, 1280).gameObject.AddComponent<RawImage>();
            inset.raycastTarget = false;
            inset.texture = Picture("PrologueMap");
            routes = Rect(story, "Routes", .5f, 0, 0, 720, 1280);
            void Route(Vector2 dest, string name, string homeName, string color)
            {
                for (int i = 1; i < 16; i++)
                {
                    float t = i / 16f;
                    var pos = Vector2.Lerp(new Vector2(-181, -263), dest, t);
                    pos.x += Mathf.Sin(t * Mathf.PI) * (dest.x < 0 ? -45 : 50);
                    var dot = Box(routes, "Trail", .5f, pos.x, pos.y, 14, 14, Wood);
                    Box(dot.transform, "Light", .5f, 0, 0, 9, 9, Gold);
                }
                var pin = Plate(routes, name, .5f, dest.x, dest.y, 264, 106, color);
                Label(pin, name, 0, 21, 30, Cream, 245);
                Label(pin, homeName, 0, -18, 22, Gold, 238);
            }
            Route(new Vector2(-167, 143), "02  麦穗镇", "火苗的故乡", "9C441C");
            Route(new Vector2(156, -34), "03  松针驿", "哨子的故乡", Teal);
            Label(Plate(routes, "Origin", .5f, -181, -267, 206, 78, Wood), "01  喵村", 0, 4, 28, Cream, 190);
            var end = Plate(routes, "Postcard", 0, 0, 180, 650, 244, "603728");
            Label(end, "奶奶，今天我走到了地图背面。", 0, 68, 32, Cream, 610);
            Label(end, "从喵村出发，沿金色道路收复城镇", 0, 15, 24, Gold, 606);
            Button(end, "Replay", .5f, -147, -56, 274, 82, "重看故事", () => ShowStory(StoryBeat.Map, true), Teal);
            Button(end, "Leave", .5f, 147, -56, 274, 82, "离开城镇", game.LeaveTown);
            villageTitle = Plate(story, "Map title", 1, 0, -247, 412, 103, "85492C");
            Label(villageTitle, "喵星球全图", 0, 5, 48, Cream, 388);
            var strip = Plate(story, "Chapter", 1, 0, -127, 348, 72, Teal);
            chapter = Label(strip, "", 0, 3, 23, Cream, 322);
            SmallButton(story, "Menu", 1, -260, -127, 155, 72, "离开城镇", game.LeaveTown, Wood, 26);
            skipButton = Button(story, "Skip", 1, 260, -127, 155, 72, "跳过", () => {
                if (replay) ShowStory(game.Book.Progress.story);
                else game.AdvanceStory(true);
            }, Wood);
            letter = Plate(story, "Letter", 0, 0, 215, 650, 326, "51312B");
            letter.gameObject.AddComponent<Button>().onClick.AddListener(ReadLine);
            var seal = Plate(letter, "Seal", .5f, -201, 152, 216, 65, "A84823");
            speakerName = Label(seal, "", 0, 3, 28, Cream, 196);
            speaker = Rect(letter, "Speaker", .5f, -234, 47, 120, 120).gameObject.AddComponent<RawImage>();
            speaker.raycastTarget = false;
            words = Label(letter, "", 0, 16, 30, Cream, 574);
            words.alignment = TextAnchor.MiddleLeft;
            words.lineSpacing = 1.15f;
            rewind = Button(letter, "Rewind", .5f, -193, -100, 198, 71, "", () => ShowStory(Prologue.Chapter(page), true), Teal);
            Label(rewind.transform, "重看本节", 0, 3, 24, Cream, 175);
            cue = Label(letter, "", 133, -98, 25, Gold, 330);
            story.gameObject.SetActive(false);
        }

        static Texture2D Picture(string key) => Resources.Load<Texture2D>("Prologue/" + key);

        void ResizeStory()
        {
            scene.rectTransform.sizeDelta = inset.rectTransform.sizeDelta = map.sizeDelta;
            scene.rectTransform.anchoredPosition = inset.rectTransform.anchoredPosition = map.anchoredPosition;
            routes.sizeDelta = story.sizeDelta;
        }

        void ReadLine()
        {
            if (game.Saving || Blocked || page == StoryBeat.Atlas) return;
            if (words.text != text) { elapsed = Mathf.Max(elapsed, text.Length / 20f + .1f); TickStory(); return; }
            if (!replay) { game.AdvanceStory(false); return; }
            var nextBeat = page + 1;
            if (nextBeat == StoryBeat.Granary || nextBeat == StoryBeat.Gate) nextBeat++;
            if (nextBeat >= game.Book.Progress.story) ShowStory(game.Book.Progress.story);
            else ShowStory(nextBeat, true);
        }

        public void ShowStory(StoryBeat beat, bool reviewing = false)
        {
            CloseWindow();
            frame.gameObject.SetActive(false);
            home.gameObject.SetActive(false);
            town.gameObject.SetActive(false);
            this.atlas.gameObject.SetActive(false);
            story.gameObject.SetActive(true);
            replay = reviewing;
            page = beat;
            elapsed = 0;
            bool atlas = beat == StoryBeat.Atlas;
            chapter.text = atlas ? "喵星球  ·  雾外的两条路" : (reviewing ? "回忆" : "序章") + (beat < StoryBeat.Granary ? "  01   全世界都在这里" :
                beat < StoryBeat.Ring ? "  02   半块栗子饼" : beat < StoryBeat.Gate ? "  03   同一扇门" : "  04   第一封回信");
            // The visitor's eye sits just under the top controls on narrow displays.
            chapter.transform.parent.gameObject.SetActive(beat < StoryBeat.Alien || beat >= StoryBeat.Gate);
            skipButton.SetActive(!atlas);
            letter.gameObject.SetActive(!atlas);
            rewind.SetActive(!reviewing && Prologue.Chapter(beat) != beat);
            villageTitle.gameObject.SetActive(beat == StoryBeat.Map);
            inset.gameObject.SetActive(atlas);
            routes.gameObject.SetActive(false);
            scene.texture = atlas ? Picture("Atlas") : beat == StoryBeat.Map || beat == StoryBeat.Postcard ? inset.texture :
                beat <= StoryBeat.Hungry ? Picture("PostOffice") : beat <= StoryBeat.Ring ? Picture("Biscuit") :
                beat < StoryBeat.Gate ? Picture("Invasion") : beat < StoryBeat.NewDoor ? Picture("Harvest") : Picture("Farewell");
            if (beat == StoryBeat.Ring || beat == StoryBeat.Alarm)
            {
                if (!bell) bell = Resources.Load<AudioClip>("Prologue/Bell");
                if (bell) game.pop.PlayOneShot(bell, .85f);
            }
            if (!atlas)
            {
                var line = Dialogue(beat);
                speakerName.text = line.name;
                text = line.line;
                speaker.enabled = line.name == "奶奶" || line.name == "阿橘" || line.name == "火苗" || line.name == "哨子";
                if (speaker.enabled)
                {
                    bool granny = line.name == "奶奶";
                    bool mail = beat == StoryBeat.Mail || beat == StoryBeat.Letters;
                    speaker.texture = Picture(granny || mail ? "PostOffice" : "Biscuit");
                    speaker.uvRect = granny ? new Rect(.60f, .61f, .23f, .129f) :
                        mail ? new Rect(.284f, .65f, .23f, .129f) :
                        line.name == "阿橘" ? new Rect(.09f, .605f, .29f, .163f) :
                        new Rect(line.name == "火苗" ? .35f : .625f, .59f, .29f, .163f);
                }
                words.rectTransform.sizeDelta = new Vector2(speaker.enabled ? 430 : 574, 198);
                words.rectTransform.anchoredPosition = new Vector2(speaker.enabled ? 75 : 0, 17);
                cue.text = reviewing ? "轻触继续回忆  ›" : beat == StoryBeat.Hungry || beat == StoryBeat.Together ? "前往布防  ›" : "轻触继续  ›";
            }
            TickStory();
        }

        public void TickStory()
        {
            if (!story.gameObject.activeSelf) return;
            elapsed += Mathf.Min(Time.unscaledDeltaTime, .1f);
            if (page == StoryBeat.Atlas)
            {
                float t = Mathf.SmoothStep(0, 1, elapsed / 1.85f);
                inset.rectTransform.localScale = Vector3.one * Mathf.Lerp(1, .115f, t);
                inset.color = new Color(1, 1, 1, Mathf.Clamp01((1 - t) * 5));
                inset.rectTransform.anchoredPosition = Vector2.Lerp(map.anchoredPosition, new Vector2(-181, -263), t);
                scene.rectTransform.localScale = Vector3.one * (1.25f - .25f * t);
                scene.rectTransform.anchoredPosition = map.anchoredPosition;
                if (t >= 1 && !routes.gameObject.activeSelf) routes.gameObject.SetActive(true);
                return;
            }
            int n = Mathf.Min(text.Length, (int)(elapsed * 20));
            if (words.text.Length != n || elapsed <= .11f) words.text = text.Substring(0, n);
            float drift = Mathf.SmoothStep(0, 1, elapsed / 5);
            scene.rectTransform.localScale = Vector3.one * (1.04f + .04f * drift);
            scene.rectTransform.anchoredPosition = map.anchoredPosition + new Vector2(9 * drift, -8 * drift);
            speaker.rectTransform.localScale = Vector3.one * (1 + .09f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(elapsed * 3)));
        }

        static (string name, string line) Dialogue(StoryBeat beat)
        {
            switch (beat)
            {
                case StoryBeat.Map: return ("灯芯邮局", "北边是猫耳缺，南边是鱼汤河。小邮差阿橘的全世界，就画在这张送信路线上。");
                case StoryBeat.Village: return ("喵村", "山口常年起雾，几代猫都没走出去过。村里只有猫，大家以为，整颗星球也只有猫。");
                case StoryBeat.Granny: return ("奶奶", "全世界的信，都送完了？");
                case StoryBeat.Mail: return ("阿橘", "一共二十三家，一家也没漏！");
                case StoryBeat.Alarm: return ("村口", "当晚，警钟突然响了。阿橘提灯赶到，泥地里多了两行陌生的爪印。");
                case StoryBeat.Prints: return ("阿橘", "咦？这两种脚印……\n都不是猫的！");
                case StoryBeat.Hungry: return ("粮仓", "一只赤狐举着快熄灭的火把，\n黑白小狗正拆村门。\n他们绕过满是铜币的集市，扑向粮仓！");
                case StoryBeat.Haystack: return ("草堆旁", "狐狸举爪投降，却还在草里翻找。阿橘拉满了弓。她捡起来的，是半块踩扁的栗子饼。");
                case StoryBeat.Biscuit: return ("火苗", "哨子，张嘴。你腿上还有伤，得吃点东西。");
                case StoryBeat.Share: return ("半块饼", "她把饼分成三份。一份递给小狗，另外两份塞进破口袋，自己只舔了舔爪上的碎屑。");
                case StoryBeat.Question: return ("阿橘", "你自己那份呢？");
                case StoryBeat.Cave: return ("火苗", "山洞里还有两个比我小的。");
                case StoryBeat.HungryDays: return ("阿橘", "等等，别走。我把弓放下了。你们是从哪儿来的？");
                case StoryBeat.EmptyBell: return ("哨子", "松针驿。这是我家的门铃。只剩它了，连铃舌也丢了。");
                case StoryBeat.Mill: return ("火苗", "三天前，天上掉下一排玻璃罐。装罐星团把我家的风车、麦田，还有驿站都缩小收走了。");
                case StoryBeat.Canal: return ("哨子", "我们沿旧水渠逃进山洞，已经两天没吃东西了。");
                case StoryBeat.Repair: return ("哨子", "门是我们撞坏的。等找到木头，我来修。");
                case StoryBeat.Promise: return ("阿橘", "这袋栗饼，先带回山洞。\n天一亮，我跟你们去找那扇门。");
                case StoryBeat.Ring: return ("空铜铃", "叮。哨子的耳朵竖了起来。那只没有铃舌的铜铃，自己响了。");
                case StoryBeat.Alien: return ("屋顶", "一个独眼小怪从屋顶滚了下来，肚子亮起了青光。");
                case StoryBeat.Wheat: return ("吞麦豆", "一整捆麦子缩成一小穗，嗖地钻进了玻璃肚子。更多闪电尾巴穿过了山雾！");
                case StoryBeat.Friends: return ("火苗", "这回你们守粮仓，我们把它们引开！");
                case StoryBeat.Where: return ("阿橘", "刚才哪儿最容易攻进来？");
                case StoryBeat.Left: return ("哨子", "左边！那块木板就是我拆的！");
                case StoryBeat.Together: return ("阿橘", "好，左边交给你。火苗，等它们挤到门口再扔！");
                case StoryBeat.Hay: return ("嘭！", "罐盖弹开，麦捆一下子变回原样，把三个小英雄全埋进了草堆。");
                case StoryBeat.Ears: return ("草堆里", "先冒出两只猫耳朵，再是一对尖狐耳。\n最后，是一条摇得飞快的狗尾巴！");
                case StoryBeat.Joined: return ("伙伴入队", "火苗和哨子加入了队伍。从今往后，大家一起守住回家的路。");
                case StoryBeat.NewDoor: return ("第二天", "哨子用两块新木板修好了门，还添了一个低低的拉环。小个子也能自己拉响门铃了。");
                case StoryBeat.Scarf: return ("灯芯邮局", "奶奶给阿橘系上红围巾，把一叠信封放进他的空邮袋。");
                case StoryBeat.Letters: return ("阿橘", "二十三封！奶奶，你把每一家的回信地址都写好啦？");
                case StoryBeat.Goodbye: return ("奶奶", "出了村，记得给全世界写信。");
                case StoryBeat.Postcard: return ("第一封信", "阿橘第一次走出村门，是为了送两个刚刚攻打过他家的小家伙回家。他翻过地图，写下第一句话……");
                default: throw new System.ArgumentOutOfRangeException(nameof(beat));
            }
        }
    }
}
