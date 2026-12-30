using UnityEngine;
using UnityEngine.UI;

namespace PawDefense
{
    sealed partial class BattleHud
    {
        sealed class Cell
        {
            public RectTransform rect;
            public Image hit, badge;
            public GameObject paw;
            public Text stars, hint;
            public Image outline;
        }

        readonly Cell[] cells = new Cell[7];
        Text mission, occupancy, summonPrice, upgradePrice, upgradeLabel, notice, saleTitle, saleDetails, saleValue;
        RectTransform toast;
        Image field;
        RawImage ghost;
        RenderTexture portrait;
        GameObject sale;
        readonly MaterialPropertyBlock preview = new MaterialPropertyBlock();
        readonly MaterialPropertyBlock reach = new MaterialPropertyBlock();
        int source = -1, pointer, hover, selected = -1;
        Vector2 origin;
        float hideNotice;
        bool dragging;
        public bool Holding => source >= 0;

        void BuildBoard()
        {
            var upgrade = Button(frame, "Upgrade", 0, -243, 75, 194, 116, "", game.Upgrade, "286990");
            upgradeLabel = Label(upgrade.transform, "", 0, 20, 29, Cream, 172);
            upgradePrice = Label(upgrade.transform, "", 0, -20, 21, Gold, 176);
            var summon = Button(frame, "Summon", 0, 243, 75, 194, 116, "", game.Summon, "D9641D");
            Label(summon.transform, "召唤", 0, 20, 32, Cream, 170);
            summonPrice = Label(summon.transform, "", 0, -20, 24, Cream, 176);

            for (int i = 0; i < cells.Length; i++)
            {
                var cell = cells[i] = new Cell();
                cell.hit = Box(frame, "Slot " + (i + 1), 0, 0, 0, 88, 136, "FFFFFF00");
                cell.rect = cell.hit.rectTransform;
                cell.hit.raycastTarget = true;
                cell.outline = Box(cell.rect, "Drop target", .5f, 0, 0, 87, 135, "FFDF52");
                cell.outline.fillCenter = false;
                cell.outline.pixelsPerUnitMultiplier = .8f;
                cell.outline.enabled = false;
                var input = cell.hit.gameObject.AddComponent<BoardSlotInput>();
                input.hud = this;
                input.index = i;
                var paw = Rect(cell.rect, "Paw", .5f, 0, -16, 54, 44);
                cell.paw = paw.gameObject;
                Box(paw, "Pad", .5f, 0, -6, 26, 17, "783B20A0");
                for (int toe = 0; toe < 4; toe++)
                    Box(paw, "Toe", .5f, (toe - 1.5f) * 10, toe == 0 || toe == 3 ? 4 : 11, 8, 10, "783B20A0");
                cell.badge = Box(cell.rect, "Rank", .5f, 0, -51, 72, 27, "40231BF0");
                cell.stars = Label(cell.badge.transform, "", 0, 1, 20, Gold, 74);
                var hint = Box(cell.rect, "Action", .5f, 0, 49, 68, 32, Teal);
                cell.hint = Label(hint.transform, "", 0, 1, 20, Gold, 64);
                hint.gameObject.SetActive(false);
            }

            toast = Plate(frame, "Feedback", .5f, 0, -175, 510, 65, Teal);
            notice = Label(toast, "", 0, 2, 24, Gold, 485);
            ghost = Rect(frame, "Drag preview", .5f, 0, 0, 154, 154).gameObject.AddComponent<RawImage>();
            ghost.raycastTarget = false;
            ghost.color = new Color(1, 1, 1, .72f);
            ghost.gameObject.SetActive(false);
            sale = Box(frame, "Sale", .5f, 0, 0, 720, 1800, "102526BB").gameObject;
            sale.GetComponent<Image>().raycastTarget = true;
            var panel = Plate(sale.transform, "Confirm", .5f, 0, 0, 540, 400, "693D2D");
            saleTitle = Label(panel, "", 0, 121, 40, Gold, 500);
            saleDetails = Label(panel, "", 0, 52, 25, Cream, 500);
            saleValue = Label(panel, "", 0, -10, 29, Gold, 500);
            Button(panel, "Cancel", .5f, -122, -109, 216, 95, "取消", () => game.CloseSale(false), Teal);
            Button(panel, "Sell", .5f, 122, -109, 216, 95, "确认出售", () => game.CloseSale(true), "C55827");
        }

        void LayoutBoard()
        {
            CancelGesture();
            // Project the stationary wall, not the jumping and aiming models.
            for (int i = 0; i < cells.Length; i++)
            {
                var p = game.battleCamera.WorldToScreenPoint(new Vector3((i - 3) * 1.2f, .65f, 0));
                var offset = new Vector2(p.x - game.Frame.center.x, p.y - game.Frame.yMin);
                cells[i].rect.anchoredPosition = offset / frame.localScale.x + Vector2.up * 15;
            }
        }

        void RefreshBoard()
        {
            var sim = game.Sim;
            int percent = game.Rules.upgradeDamagePermille / 10;
            occupancy.text = $"{sim.Occupied}/{cells.Length} 格   ·   伤害 +{sim.DamageBonusPermille / 10}%";
            summonPrice.text = $"{sim.SummonCost} 金";
            upgradeLabel.text = sim.UpgradeCost == 0 ? "已满级" : $"强化 {sim.UpgradeLevel} 级";
            upgradePrice.text = sim.UpgradeCost == 0 ? $"全队 +{sim.DamageBonusPermille / 10}%" : $"{sim.UpgradeCost} 金  +{percent}%";
            mission.text = sim.Occupied == 0 ? "点击召唤  ·  首只必得猎猫" : "拖到空格换位  ·  准备好就开战";
            instructions.text = "点按看射程  ·  同星同宠合成  ·  拖出出售";
            upgradeLabel.transform.parent.gameObject.SetActive(!game.Tutorial);
            summonPrice.transform.parent.gameObject.SetActive(!game.Tutorial || (!game.Started && sim.SummonCount < (sim.StageId == "granary" ? 2 : 3)));
            if (game.Tutorial)
            {
                bool first = sim.StageId == "granary";
                coins.text = first ? "守住粮仓" : "并肩作战";
                occupancy.text = first ? "猫咪守卫  ·  不出售" : "临时小队  ·  不出售";
                summonPrice.text = first ? "猫咪" : sim.SummonCount == 0 ? "阿橘" : sim.SummonCount == 1 ? "哨子" : "火苗";
                mission.text = sim.ReadyToStart ? "准备好了，开始守城！" : first ?
                    (sim.SummonCount < 2 ? $"召唤两只猫咪  ·  {sim.SummonCount} / 2" : "把一只猫拖到另一只猫上") :
                    (sim.SummonCount == 0 ? "召唤阿橘，守住村门" : sim.SummonCount == 1 ? "召唤哨子，守在阿橘左边" : "召唤火苗，补上群攻位");
                instructions.text = first ? "同星猫咪合成二星  ·  点击可看射程" : "哨音减速  ·  火球打群  ·  弓箭补漏";
            }
            var panel = (RectTransform)intro.transform;
            float anchor = game.Tutorial ? 1 : .5f;
            panel.anchorMin = panel.anchorMax = new Vector2(.5f, anchor);
            panel.anchoredPosition = Vector2.up * (game.Tutorial ? -308 : 42);
            PositionLaunch();
            launch.SetActive(!game.Started && sim.ReadyToStart);
            for (int i = 0; i < cells.Length; i++)
            {
                int star = sim.StarAt(i);
                var cell = cells[i];
                cell.paw.SetActive(star == 0);
                cell.badge.gameObject.SetActive(star > 0);
                cell.stars.text = new string('★', star);
            }
            int slot = game.SaleSlot;
            sale.SetActive(slot >= 0);
            if (slot < 0) return;
            saleTitle.text = sim.PetAt(slot).name + "   " + cells[slot].stars.text;
            saleDetails.text = $"第 {slot + 1} 格   ·   单次伤害 {sim.DamageAt(slot)}";
            saleValue.text = $"出售返还 {sim.SellPrice(slot)} 金";
        }

        public void Notify(string text)
        {
            notice.text = text;
            toast.gameObject.SetActive(text.Length != 0);
            hideNotice = Time.unscaledTime + 1.25f;
        }

        public void TickBoard()
        {
            if (toast.gameObject.activeSelf && Time.unscaledTime >= hideNotice) toast.gameObject.SetActive(false);
        }

        void HideRange() => SelectRange(-1);

        void SelectRange(int slot)
        {
            if (selected == slot) return;
            if (selected >= 0) cells[selected].outline.enabled = false;
            selected = slot;
            var radius = slot < 0 ? 0 : game.Sim.PetAt(slot).rangeCm * .01f;
            if (slot >= 0) cells[slot].outline.enabled = true;
            game.meadow.GetPropertyBlock(reach);
            reach.SetVector("_Reach", new Vector4((slot - 3) * 1.2f, radius, 0, 0));
            reach.SetVector("_Lane", new Vector4(BattleView.LaneStart, BattleView.LaneScale, game.HalfLane, 0));
            game.meadow.SetPropertyBlock(reach);
            // Keep the range boundary clear during deployment.
            PositionLaunch();
            intro.SetActive(!game.Started && slot < 0);
        }

        void PositionLaunch()
        {
            var rect = (RectTransform)launch.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, game.Tutorial ? 1 : .5f);
            rect.anchoredPosition = Vector2.up * (game.Tutorial ? -430 : selected < 0 ? -78 : 115);
        }

        void RenderPortrait()
        {
            var body = game.defenders[source].GetComponentInChildren<MeshRenderer>();
            if (!portrait)
            {
                portrait = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32) { name = "Pet drag preview" };
                ghost.texture = portrait;
            }
            DrawPortrait(body, portrait, -24);
        }

        void DrawPortrait(MeshRenderer body, RenderTexture target, float angle)
        {
            var mesh = body.GetComponent<MeshFilter>().sharedMesh;
            var material = body.sharedMaterial;
            if (!target.IsCreated()) target.Create();
            var bounds = body.bounds;
            float extent = Mathf.Max(bounds.extents.x, bounds.extents.y) * 1.23f;
            var projection = Matrix4x4.Ortho(-extent, extent, -extent, extent, .01f, 10);
            var view = Matrix4x4.Translate(Vector3.back * 5) * Matrix4x4.Scale(new Vector3(1, 1, -1))
                * Matrix4x4.Rotate(Quaternion.Euler(angle, 0, 0)) * Matrix4x4.Translate(-bounds.center);
            body.GetPropertyBlock(preview);
            preview.SetMatrix("_PreviewVP", GL.GetGPUProjectionMatrix(projection, true) * view);
            using (var commands = new UnityEngine.Rendering.CommandBuffer())
            {
                commands.SetRenderTarget(target);
                commands.ClearRenderTarget(true, true, Color.clear);
                commands.DrawMesh(mesh, body.localToWorldMatrix, material, 0, material.FindPass("PetPreview"), preview);
                Graphics.ExecuteCommandBuffer(commands);
            }
        }

        public void Dispose()
        {
            landscape?.Dispose();
            if (!portrait) return;
            portrait.Release();
            Object.Destroy(portrait);
        }

        public void PressSlot(int slot, int id, Vector2 screen)
        {
            if (Holding || !game.CanManage || game.Sim.PetAt(slot) == null) return;
            source = slot;
            pointer = id;
            origin = screen;
            hover = -2;
            Notify("");
        }

        int SlotAt(Vector2 screen)
        {
            for (int i = 0; i < cells.Length; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint(cells[i].rect, screen)) return i;
            return -1;
        }

        public void DragSlot(int slot, int id, Vector2 screen)
        {
            if (slot != source || id != pointer || !game.CanManage) return;
            if (!dragging)
            {
                if (Vector2.Distance(screen, origin) < 12 * frame.localScale.x) return;
                HideRange();
                dragging = true;
                RenderPortrait();
                ghost.gameObject.SetActive(true);
                for (int i = 0; i < cells.Length; i++)
                {
                    var cell = cells[i];
                    if (i == source) cell.hit.color = Hex("F9D99A60");
                    if (game.Sim.CanMove(source, i) != BoardResult.Ok) continue;
                    cell.outline.enabled = true;
                    cell.hint.transform.parent.gameObject.SetActive(true);
                    cell.hint.text = game.Sim.PetAt(i) == null ? "↓" : "合成";
                }
            }
            var position = screen + Vector2.up * (132 * frame.localScale.x);
            float margin = ghost.rectTransform.rect.width * .4f * frame.localScale.x;
            position.x = Mathf.Clamp(position.x, margin, Screen.width - margin);
            position.y = Mathf.Min(position.y, Screen.height - margin);
            ghost.rectTransform.anchoredPosition = (position - game.Frame.center) / frame.localScale.x;
            int to = SlotAt(screen);
            if (to == hover) return;
            if (hover >= 0 && hover != source) cells[hover].hit.color = Color.clear;
            hover = to;
            if (hover >= 0 && hover != source)
                cells[hover].hit.color = Hex(cells[hover].outline.enabled ? "FFF08A68" : "F4433660");
        }

        public void ReleaseSlot(int slot, int id, int target, GameObject hit, Vector2 screen)
        {
            if (slot != source || id != pointer) return;
            source = -1;
            bool valid = game.CanManage && hit && new Rect(0, 0, Screen.width, Screen.height).Contains(screen);
            if (!dragging)
            {
                if (valid && target == slot) SelectRange(selected == slot ? -1 : slot);
                return;
            }
            CancelGesture();
            if (!valid) return;
            if (target >= 0) game.Drop(slot, target);
            else if (hit == field.gameObject)
            {
                // Gaps between slots are part of the wall, not a sale target.
                var row = cells[0].rect;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(row, screen, null, out var local);
                if (Mathf.Abs(local.y) > row.rect.height * .5f) game.AskSale(slot, screen);
            }
        }

        public void CancelGesture()
        {
            HideRange();
            source = -1;
            if (!dragging) return;
            dragging = false;
            ghost.gameObject.SetActive(false);
            foreach (var cell in cells)
            {
                cell.hit.color = Color.clear;
                cell.hint.transform.parent.gameObject.SetActive(false);
                cell.outline.enabled = false;
            }
        }
    }
}
