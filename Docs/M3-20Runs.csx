// 首关配对测试：固定五对召唤/祝福种子，四策略共用；只读当前局面，不预抽、不重试。
// 偏合成：开局三只，能合就合，优先召唤；均衡：三只起，五/六/七只时分别攒钱升一级。
// 低操作少召唤：开局两只，此后每波初至多点一次，补到四只后先升满再补位，不拖动。
// 优先升级：三只起，先攒满三级再扩编。除低操作外每逻辑秒至多操作一次，满格可合成腾位。
// 祝福按各自偏好从左到右排序，缺满一次修复量时优先修墙。未到的波次和失败局通关秒数留空。
var assets = UnityEngine.Application.dataPath;
var content = UnityEngine.JsonUtility.FromJson<PawDefense.Content>(System.IO.File.ReadAllText(assets + "/Game/Configs/first-stage.json"));
var output = System.IO.Path.GetFullPath(assets + "/../../Docs/M3-20Runs.csv");
var summonSeeds = new[] { 73129, 459167203, 913507811, 1324680571, 1983017429 };
var choiceSeeds = new[] { 1789230161, 650491827, 1463720953, 207513461, 1018267349 };
var plans = new[] { "偏合成", "均衡", "低操作少召唤", "优先升级" };
var preferences = new[] {
    "merge_bonus cash cat_volley fox_blast haste team_power ice_mark long_frost repair",
    "cat_volley fox_blast team_power haste ice_mark cash long_frost merge_bonus repair",
    "haste team_power cat_volley ice_mark fox_blast long_frost cash repair merge_bonus",
    "cash haste cat_volley team_power fox_blast ice_mark long_frost merge_bonus repair"
};
var waves = new[] { 2, 4, 6, 8 };
var csv = new System.Text.StringBuilder("局号,配对组,召唤种子,祝福种子,策略,胜败,失败波次,合成次数,召唤数,强化级,剩余墙血,剩余金币,通关时长秒,总逻辑毫秒,选择次数");
foreach (int w in waves) csv.Append($",第{w}波候选1/候选2/候选3/所选,第{w}波所选");
csv.AppendLine();
var wins = new int[plans.Length];
int runs = 0, victories = 0, choices = 0;
long winMs = 0;
for (int group = 0; group < summonSeeds.Length; group++)
for (int p = 0; p < plans.Length; p++)
{
    int summonSeed = summonSeeds[group], choiceSeed = choiceSeeds[group];
    var s = new PawDefense.BattleSim(content, summonSeed, choiceSeed);
    var priority = preferences[p].Split(' ');
    var fields = new string[8];
    int n = 0, steps = 0, lastWave = 1, slots = content.rules.slotCount;
    void Check(bool ok, string reason)
    {
        if (!ok) throw new System.InvalidOperationException($"{plans[p]} {summonSeed}/{choiceSeed} 第{s.Wave}波 {s.TimeMs}ms：{reason}");
    }
    string Ids(System.Collections.Generic.IReadOnlyList<PawDefense.SkillDef> cards) =>
        string.Join("/", System.Linq.Enumerable.Select(cards, card => card.id));
    object Snapshot() => new {
        s.TimeMs, s.Wave, s.BreakMs, s.Gold, s.WallHp, s.Kills, s.Won, s.Lost, s.AwaitingChoice,
        Mobs = s.Mobs.Count, Shots = s.Attacks.Count, Offered = Ids(s.Choices), Taken = Ids(s.Picked)
    };
    void SelectCard()
    {
        Check(n < waves.Length && s.Wave == waves[n] && s.Mobs.Count == 0 && s.Attacks.Count == 0, "选牌时机错误");
        Check(s.Choices.Count == 3 && s.Picked.Count == n, "候选或已选数量错误");
        var ids = new System.Collections.Generic.HashSet<string>();
        bool general = false;
        var best = s.Choices[0];
        int rank = int.MaxValue;
        foreach (var card in s.Choices)
        {
            int r = System.Array.IndexOf(priority, card.id);
            Check(r >= 0 && ids.Add(card.id), "未知或重复候选");
            bool eligible = string.IsNullOrEmpty(card.requiresPet);
            general |= eligible;
            for (int i = 0; i < slots; i++) eligible |= s.PetAt(i)?.id == card.requiresPet;
            int stacks = 0;
            foreach (var old in s.Picked) if (old.id == card.id) stacks++;
            Check(eligible && stacks < card.maxStacks, "缺宠或已满层：" + card.id);
            if (card.id == "repair")
            {
                Check(s.WallHp < s.MaxHp, "满血出修墙");
                if (s.MaxHp - s.WallHp >= card.value) r = -1;
            }
            if (r < rank) { best = card; rank = r; }
        }
        Check(general, "缺通用牌");
        var before = Snapshot();
        Check(!s.Choose("__invalid__") && before.Equals(Snapshot()), "非法选择改变状态");
        for (int i = 0; i < 45; i++) // 超过正常波间的 40 步
        {
            s.Step();
            Check(before.Equals(Snapshot()), "待选未冻结或发生重抽");
        }
        fields[2*n] = string.Join("/", System.Linq.Enumerable.Select(s.Choices, card => card.name)) + "/" + best.name;
        fields[2*n+1] = best.name;
        int gold = s.Gold + (best.id == "cash" ? best.value : 0);
        int hp = System.Math.Min(s.MaxHp, s.WallHp + (best.id == "repair" ? best.value : 0));
        Check(s.Choose(best.id) && !s.AwaitingChoice && s.Choices.Count == 0, "未正常结束选择");
        Check(s.Picked.Count == n+1 && s.Picked[n].id == best.id && s.Gold == gold && s.WallHp == hp, "选牌入账错误");
        var after = Snapshot();
        Check(!s.Choose(best.id) && after.Equals(Snapshot()), "重复选择生效");
        n++;
    }
    bool Merge()
    {
        for (int a = 0; a < slots; a++)
        for (int b = a+1; b < slots; b++)
        {
            if (s.PetAt(b) == null || s.CanMove(a, b) != PawDefense.BoardResult.Ok) continue;
            int count = s.MergeCount;
            Check(s.Move(a, b) == PawDefense.BoardResult.Ok && s.MergeCount == count+1, "合成计数错误");
            return true;
        }
        return false;
    }
    void Summon() => Check(s.Summon(out _) == PawDefense.BoardResult.Ok, "召唤失败");
    void Manage()
    {
        bool saving = s.UpgradeCost > 0 && (p == 3 || (p == 1 && s.Occupied >= 5+s.UpgradeLevel) || (p == 2 && s.Occupied >= 4));
        if (!saving)
        {
            if (p == 0 && Merge()) return;
            if (s.Gold < s.SummonCost) return;
            if (s.Occupied < slots) { Summon(); return; }
            if (p != 2 && Merge()) return;
        }
        if (s.UpgradeCost > 0 && s.Gold >= s.UpgradeCost)
            Check(s.Upgrade() == PawDefense.BoardResult.Ok, "强化失败");
    }
    for (int i = 0; i < (p == 2 ? 2 : 3); i++) Summon();
    while (!s.Won && !s.Lost)
    {
        Check(++steps <= 24000, "超过步数上限");
        if (s.AwaitingChoice) SelectCard();
        if (p == 2 ? s.Wave != lastWave : s.TimeMs % 1000 == 0) Manage();
        lastWave = s.Wave;
        s.Step();
        Check(s.TimeMs == steps * 50, "逻辑时钟异常");
    }
    Check(s.Won != s.Lost && (!s.Won || s.Wave == 10) && !s.AwaitingChoice, "结算异常");
    Check(n == System.Array.FindAll(waves, w => w < s.Wave).Length && s.Picked.Count == n, "已清波次漏选");
    Check(s.SummonCount - s.MergeCount == s.Occupied, "棋盘计数不符");
    choices += n;
    if (s.Won) { wins[p]++; victories++; winMs += s.TimeMs; }
    string seconds = s.Won ? (s.TimeMs / 1000.0).ToString("F2", System.Globalization.CultureInfo.InvariantCulture) : "";
    csv.Append(string.Join(",", ++runs, group+1, summonSeed, choiceSeed, plans[p], s.Won ? "胜" : "败",
        s.Lost ? s.Wave.ToString() : "", s.MergeCount, s.SummonCount, s.UpgradeLevel, s.WallHp, s.Gold, seconds, s.TimeMs, n));
    foreach (var field in fields) csv.Append(",\"").Append((field ?? "").Replace("\"", "\"\"")).Append('"');
    csv.AppendLine();
}
System.IO.File.WriteAllText(output, csv.ToString(), new System.Text.UTF8Encoding(true));
string summary = $"{runs}局 {victories}胜{runs-victories}败，选牌校验{choices}次";
if (victories > 0) summary += $"，平均通关{winMs / (1000.0 * victories):F2}秒";
for (int p = 0; p < plans.Length; p++) summary += $"；{plans[p]} {wins[p]}/5";
return summary + "\n" + output;
