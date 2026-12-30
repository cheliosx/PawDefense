using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

namespace PawDefense
{
    sealed partial class BattleHud
    {
        GameObject back, restart, next, save, abandon, busy;
        RectTransform home, windows, confirm, map, slots, welcome;
        Text levelName, dialogTitle, dialogMessage, confirmCaption, recent;
        GameObject cancel;
        UnityAction accept;
        readonly Text[] slotHeading = new Text[3], slotInfo = new Text[3];
        int preferred;
        public bool Blocked => windows && windows.gameObject.activeSelf;

        Text SmallButton(Transform parent, string name, float anchor, float x, float y, float w, float h,
            string caption, UnityAction click, string color, int size = 26)
        {
            var button = Button(parent, name, anchor, x, y, w, h, "", click, color);
            return Label(button.transform, caption, 0, 3, size, Cream, w - 18);
        }

        void BuildHome(Transform canvas)
        {
            home = Rect(canvas, "Home", .5f, 0, 0, 720, 1280);
            map = Rect(home, "Cover", .5f, 0, 0, 720, 1280);
            map.gameObject.AddComponent<RawImage>().texture = Picture("Farewell");
            welcome = Rect(home, "Welcome", .5f, 0, 0, 720, 1280);
            var banner = Plate(welcome, "Title", 1, 0, -192, 516, 140, "8D4228");
            Label(banner, "萌爪守城队", 0, 6, 74, Cream, 468);
            var ribbon = Plate(welcome, "World", 1, 0, -272, 338, 66, Teal);
            Label(ribbon, "喵星球  ·  归家之旅", 0, 3, 28, Gold, 310);
            var play = Button(welcome, "Play", 0, 0, 278, 438, 118, "", () => {
                if (preferred < 0) PickSlot(true);
                else game.SelectBook(preferred);
            });
            Label(play.transform, "开始游戏", 0, 19, 42, Cream, 398);
            recent = Label(play.transform, "", 0, -24, 22, Cream, 392);
            Button(welcome, "Saves", 0, 0, 144, 394, 100, "选择存档", () => PickSlot(true), Teal);
            slots = Plate(home, "Saves", .5f, 0, 0, 618, 844, "693C2C");
            Label(slots, "选择存档", 0, 343, 44, Gold, 554);
            for (int i = 0; i < slotHeading.Length; i++)
            {
                int n = i;
                var row = Button(slots, "Slot " + (i + 1), .5f, 0, 199 - i * 184, 534, 160, "", () => game.SelectBook(n), Teal);
                slotHeading[i] = Label(row.transform, "", 0, 26, 32, Cream, 490);
                slotInfo[i] = Label(row.transform, "", 0, -24, 22, Gold, 490);
            }
            Button(slots, "Back", .5f, 0, -331, 312, 92, "返回", () => PickSlot(false));
            PickSlot(false);
            BuildWorld(canvas);
            BuildStory(canvas);
            windows = Rect(canvas, "Windows", .5f, 0, 0, 720, 1280);
            var shade = Box(windows, "Shade", .5f, 0, 0, 720, 1280, "092027C9");
            shade.raycastTarget = true;
            confirm = Plate(windows, "Confirm", .5f, 0, 0, 630, 410, "6E3D2A");
            dialogTitle = Label(confirm, "", 0, 131, 41, Gold, 592);
            dialogMessage = Label(confirm, "", 0, 28, 25, Cream, 582);
            dialogMessage.rectTransform.sizeDelta = new Vector2(582, 133);
            cancel = Button(confirm, "Cancel", .5f, -134, -109, 242, 94, "取消", CloseWindow, Teal);
            var ok = Button(confirm, "OK", .5f, 134, -109, 242, 94, "", () => {
                var action = accept;
                CloseWindow();
                action?.Invoke();
            });
            confirmCaption = Label(ok.transform, "", 0, 3, 33, Cream, 222);
            windows.gameObject.SetActive(false);
            busy = Box(canvas, "Saving", .5f, 0, 0, 720, 1280, "00000000").gameObject;
            busy.GetComponent<Image>().raycastTarget = true;
        }

        void ResizeHome(float scale, Vector2 fullSize)
        {
            foreach (var rect in new[] { home, windows, story, atlas, town, welcome })
            {
                rect.localScale = frame.localScale;
                rect.sizeDelta = frame.sizeDelta;
                rect.anchoredPosition = frame.anchoredPosition;
            }
            welcome.localScale = Vector3.one;
            welcome.anchoredPosition = Vector2.zero;
            var shade = (RectTransform)windows.GetChild(0);
            mapSurface.sizeDelta = shade.sizeDelta = fullSize + Vector2.one * 16;
            mapSurface.anchoredPosition = map.anchoredPosition = shade.anchoredPosition = -frame.anchoredPosition / scale;
            float width = Mathf.Max(fullSize.x, fullSize.y * 9 / 16);
            map.sizeDelta = new Vector2(width, width * 16 / 9) + Vector2.one * 2;
            ((RectTransform)busy.transform).sizeDelta = fullSize * scale;
            ResizeStory();
            if (landscape != null && landscape.Root.activeSelf) FrameWorld();
        }

        void PickSlot(bool pick)
        {
            welcome.gameObject.SetActive(!pick);
            slots.gameObject.SetActive(pick);
        }

        public void ShowHome(SaveBook[] books)
        {
            CloseWindow();
            HideWorld();
            frame.gameObject.SetActive(false);
            home.gameObject.SetActive(true);
            PickSlot(false);
            preferred = -1;
            var latest = System.DateTime.MinValue;
            for (int i = 0; i < books.Length; i++)
            {
                var book = books[i];
                slotHeading[i].transform.parent.GetComponent<Button>().interactable = book != null;
                string slot = $"存档 {i + 1:00}    ";
                if (book == null)
                {
                    slotHeading[i].text = slot + "无法读取";
                    slotInfo[i].text = "原文件已保留，请检查后重启";
                    continue;
                }
                if (book.Current.revision == 0)
                {
                    if (preferred < 0) preferred = i;
                    slotHeading[i].text = slot + "新的旅程";
                    slotInfo[i].text = "空存档  ·  从喵村出发";
                    continue;
                }
                var date = System.DateTime.Parse(book.Current.savedAtUtc).ToLocalTime();
                if (date >= latest) { latest = date; preferred = i; }
                var w = book.Progress.world;
                slotHeading[i].text = slot + $"已占领 {w.Count} / 30 城";
                string phase = book.Run != null ? $"{game.Data.FindStage(book.Run.stageId).name} 第 {book.Run.nextWave} 波" :
                    w.alert > 0 ? WorldData.Get(w.alert).name + "告急" : book.Progress.story == StoryBeat.Atlas ? $"国库 {w.gold} 金" : "喵村序章";
                slotInfo[i].text = $"{phase}   ·   {date:MM-dd HH:mm}";
            }
            recent.text = preferred < 0 ? "暂无可用存档" : $"存档 {preferred + 1:00}  ·  " + (books[preferred].Current.revision == 0 ? "新的旅程" : "继续旅程");
        }

        public void ShowBattle()
        {
            CloseWindow();
            HideWorld();
            home.gameObject.SetActive(false);
            frame.gameObject.SetActive(true);
            LayoutBoard();
        }

        public void SetBusy(bool value) => busy.SetActive(value);

        void CloseWindow()
        {
            accept = null;
            windows.gameObject.SetActive(false);
        }

        public void Dialog(string heading, string body, string action, UnityAction click, bool canCancel = true)
        {
            CloseWindow();
            windows.gameObject.SetActive(true);
            dialogTitle.text = heading;
            dialogMessage.text = body;
            cancel.SetActive(canCancel);
            confirmCaption.text = action;
            ((RectTransform)confirmCaption.transform.parent).anchoredPosition = new Vector2(canCancel ? 134 : 0, -109);
            accept = click;
        }
    }
}
