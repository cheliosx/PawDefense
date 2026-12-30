using System;
using System.Collections.Generic;
using System.Globalization;

namespace PawDefense
{
    // Map data is shared. Ownership, garrisons and claimed bonuses belong to the save, not the town.
    public sealed class TownDef
    {
        public readonly int id, bonus;
        public readonly int[] parents, recruits;
        public readonly bool food;
        public readonly string name, product, region, landmark, letter;
        internal readonly int dartShare, lidShare;

        internal TownDef(int id, string name, string landmark, int[] parents, int first, int second,
            int bonus, bool food, string product, int dartShare, int lidShare, string letter)
        {
            this.id = id;
            this.name = name;
            this.landmark = landmark;
            this.parents = parents;
            recruits = new[] { first, second };
            this.bonus = bonus;
            this.food = food;
            this.product = product;
            region = WorldData.Region(id);
            this.dartShare = dartShare;
            this.lidShare = lidShare;
            this.letter = letter;
        }
    }

    public static class WorldData
    {
        static readonly string[] Regions = { "橡果乡", "星汊水乡", "青竹岭", "赤砂峡", "霜冠山", "烬灯群峰" };
        internal static string Region(int id) => Regions[(id - 1) / 5];

        static readonly (string name, int price)[] Breeds =
        {
            ("橘猫", 100), ("银渐层", 100), ("边牧", 100), ("赤狐", 100), ("垂耳兔", 100),
            ("哈士奇", 150), ("雪兔", 100), ("缅因猫", 150), ("四眼包金", 150), ("欧亚水獭", 100),
            ("三花猫", 100), ("柴犬", 150), ("白色华卡约羊驼", 150), ("红棕小熊猫", 100), ("黑白大熊猫", 150),
            ("金丝猴", 150), ("沙狐", 100), ("棕白大熊猫", 200), ("孟加拉虎", 150), ("岩羊", 100),
            ("苏利羊驼", 150), ("金雕", 150), ("非洲狮", 200), ("北极狐", 100), ("萨摩耶", 100),
            ("东北虎", 200), ("布偶猫", 150), ("雪豹", 200), ("亚洲狮", 200), ("深栗山地小熊猫", 150)
        };

        // Last two numbers are the share of the wave budget spent on darts and lids. Beans fill the rest.
        // Parents are map edges: 21 needs both branches; the all-lights check at 30 is a campaign rule.
        static readonly TownDef[] Towns =
        {
            new TownDef(1, "喵村", "灯芯邮局", Array.Empty<int>(), 1, 2, 0, true, "栗饼", 10, 8,
                "奶奶在邮局门口点亮了第一盏灯。阿橘，地图背面的信也寄回来吧！"),
            new TownDef(2, "麦穗镇", "麦田烤炉", new[] { 1 }, 2, 5, 60, true, "麦粉", 8, 14,
                "银铃领我们找到了火苗的家人。烤炉修好了，两个小家伙抢着给姐姐留饼。"),
            new TownDef(3, "松针驿", "松林驿站", new[] { 1 }, 3, 6, 60, false, "松梁", 42, 8,
                "哨子找回了驿站伙伴，亲手把铜铃挂回门框。第一车信送往喵村。"),
            new TownDef(4, "蜂窗堡", "树洞蜂房", new[] { 2, 3 }, 4, 7, 60, false, "蜂蜡框", 12, 45,
                "团雪用蜂蜡补好了灯罩。光从六角小窗透出来，照见了通往石桥的路。"),
            new TownDef(5, "橡果关", "石拱桥", new[] { 4 }, 8, 2, 100, false, "桥桩", 6, 52,
                "咔嚓仓长的星罐打开了！火苗认出叶片上的红布，托大家把风车送回麦穗镇。"),

            new TownDef(6, "水车港", "分洪轮", new[] { 5 }, 9, 3, 80, true, "鱼干", 36, 32,
                "水车转了半圈，卡在轮底的渡船就浮了起来。船灯一盏接一盏亮到对岸。"),
            new TownDef(7, "芦帆埠", "芦苇船厂", new[] { 6 }, 10, 5, 80, false, "桅杆", 60, 10,
                "浪花从卷起的芦帆里抖出半张河图，背面还画着莲子湾的浅滩。"),
            new TownDef(8, "莲子湾", "莲花浮田", new[] { 6 }, 11, 4, 80, true, "莲蓉", 12, 22,
                "我们把顺水漂来的空饭盒还给花卷。再打开时，里面装满了莲蓉糕。"),
            new TownDef(9, "听潮市", "吊脚夜市", new[] { 7, 8 }, 12, 7, 80, false, "木箱", 38, 38,
                "夜市重开了。摊主翻到账本的最后一页，上面记着给失散船工留的热饭。"),
            new TownDef(10, "双闸城", "双船闸", new[] { 9 }, 13, 9, 120, true, "稻米", 22, 54,
                "两扇船闸同时升起。左岸捎来一节青竹，右岸捎来一把红砂。"),

            new TownDef(11, "笋尖寨", "竹梯田", new[] { 10 }, 14, 10, 100, true, "春笋", 10, 64,
                "栗尾扶起被扣盖虫压弯的路牌。水顺着箭头流进梯田，露出一排小笋尖。"),
            new TownDef(12, "青瓷坞", "水碓作坊", new[] { 11 }, 15, 11, 100, false, "竹架", 18, 14,
                "水碓重新落锤，我们循着敲击声，在碎瓷里拼出了归家灯的底座。"),
            new TownDef(13, "云梯镇", "竹缆索道", new[] { 11 }, 16, 8, 100, false, "竹索", 50, 26,
                "第一只竹篮钻进云里，再下来时，多了一封盖着云顶邮戳的回信。"),
            new TownDef(14, "百味谷", "林菇棚", new[] { 12, 13 }, 17, 14, 100, true, "香菇", 44, 34,
                "吞麦豆打了个嗝，吐出一袋菌种。当晚，整条山谷都亮起了蘑菇灯。"),
            new TownDef(15, "鸣竹庭", "竹管风琴", new[] { 14 }, 18, 15, 140, false, "空心竹", 8, 70,
                "可可把风琴的低音记在信纸上。只要和峡谷的号角合奏，就能打开雪门。"),

            new TownDef(16, "落霞渡", "红岩浅渡", new[] { 10 }, 19, 13, 100, true, "红枣", 32, 42,
                "红帆升起，浅滩上露出一串脚印。原来山谷里的居民一直在等船回家。"),
            new TownDef(17, "悬铃桥", "峡壁绳桥", new[] { 16 }, 20, 16, 100, false, "绳板", 64, 12,
                "哨子给桥两头系上铃铛。对岸摇了三下，这边也回了三下。"),
            new TownDef(18, "琥珀井", "绿洲水井", new[] { 16 }, 21, 12, 100, true, "蜜瓜", 18, 60,
                "捞起最后一只星罐，井水涨了回来。流苏把第一桶水浇给了瓜藤。"),
            new TownDef(19, "风刃台", "孤柱风塔", new[] { 17, 18 }, 22, 17, 100, false, "风轮", 26, 56,
                "天羽拆掉星团装上的逆风哨，风塔重新指向了回声堡。"),
            new TownDef(20, "回声堡", "石号角", new[] { 19 }, 23, 19, 140, true, "晒饼", 46, 36,
                "石号角吹出清亮的高音。狮阳说，把它和竹庭的低音合起来，就是雪门的钥匙。"),

            new TownDef(21, "雪线驿", "雪橇站", new[] { 15, 20 }, 24, 6, 120, false, "雪橇木", 56, 20,
                "竹管和号角在山口相遇，雪门应声而开。第一队雪橇载着邮袋上路了。"),
            new TownDef(22, "绒雪村", "羊驼牧场", new[] { 21 }, 25, 21, 120, true, "奶酪", 40, 42,
                "牧道上挂起一条条彩围巾。小羊驼们一眼就认出了自家的花纹。"),
            new TownDef(23, "蓝冰埠", "冰川栈道", new[] { 21 }, 26, 18, 120, false, "防冻板", 34, 50,
                "雪纹从冰里凿出一只信筒。栈道的灯亮起来时，第一封冻住的信也化开了。"),
            new TownDef(24, "极光镇", "观星穹顶", new[] { 22, 23 }, 27, 22, 120, true, "冻莓", 10, 40,
                "穹顶下的星盘又转了。极光掠过地图，照出星罐运往熔山的航线。"),
            new TownDef(25, "霜钟城", "蓝冰钟楼", new[] { 24 }, 28, 24, 160, false, "钟架", 16, 68,
                "飞白敲响霜钟，积雪从隘口滑落。山那头的孩子们终于听见了钟声。"),

            new TownDef(26, "黑糖坡", "火山灰田", new[] { 25 }, 29, 20, 140, true, "烤薯", 48, 38,
                "第一茬薯苗从灰土里探出头来。赤鬃给喵村寄来一只热乎乎的烤薯。"),
            new TownDef(27, "赤釉窑", "熔岩陶窑", new[] { 26 }, 30, 26, 140, false, "炭木", 24, 62,
                "炭糖把新烧好的耐热灯罩举过头顶。窑火映在釉上，像一颗金色的小星星。"),
            new TownDef(28, "温泉坳", "地热泉眼", new[] { 26 }, 23, 25, 140, true, "温泉蛋", 54, 30,
                "引开涌泉，雾气散了。我们发现一条直通熔心门的旧邮路。"),
            new TownDef(29, "熔心门", "玄武岩闸", new[] { 27, 28 }, 28, 27, 140, false, "闸轮", 14, 72,
                "闸轮转动，地图上的灯一盏盏回应。只有二十九盏齐亮，长明塔才找得准家。"),
            new TownDef(30, "长明塔", "火口灯塔", new[] { 29 }, 30, 29, 300, true, "灯芯籽", 40, 46,
                "藏星大王松开了最后一只星罐。三十灯同亮，奶奶把地图翻过来，接着画。")
        };

        public static TownDef Get(int id)
        {
            if (id < 1 || id > Towns.Length) throw new ArgumentOutOfRangeException(nameof(id));
            return Towns[id - 1];
        }

        static (string name, int price) Template(int breed)
        {
            if (breed < 1 || breed > Breeds.Length) throw new ArgumentOutOfRangeException(nameof(breed));
            return Breeds[breed - 1];
        }

        public static string Breed(int breed) => Template(breed).name;
        public static int Price(int breed) => Template(breed).price;

        const string AttackPrefix = "attack-", DefensePrefix = "defense-";

        public static string StageId(int id, bool defense) =>
            (defense ? DefensePrefix : AttackPrefix) + Get(id).id.ToString("D2", CultureInfo.InvariantCulture);

        public static int City(string stageId)
        {
            if (stageId == null) return 0;
            int start = stageId.Length - 2;
            if (!(start == AttackPrefix.Length && stageId.StartsWith(AttackPrefix, StringComparison.Ordinal)) &&
                !(start == DefensePrefix.Length && stageId.StartsWith(DefensePrefix, StringComparison.Ordinal))) return 0;
            int tens = stageId[start] - '0', units = stageId[start + 1] - '0';
            if (tens < 0 || tens > 9 || units < 0 || units > 9) return 0;
            int id = tens * 10 + units;
            return id <= Towns.Length ? id : 0;
        }

        public static bool Defense(string stageId) => City(stageId) != 0 && stageId.StartsWith(DefensePrefix, StringComparison.Ordinal);

        // 1 bean, 1/2 dart or 1/3 lid per point. Equal budgets pay equal gold across alternate routes.
        static readonly int[] WaveBudget = { 8, 12, 16, 20, 24, 29, 34, 39, 44, 50 };

        internal static StageDef BuildStage(int city, bool defense)
        {
            var town = Get(city);
            var stage = new StageDef
            {
                id = StageId(city, defense), name = (defense ? "守·" : "攻·") + town.name,
                mode = BattleMode.Strategy, mapKey = "maps/village", prerequisiteId = "",
                wallMaxHp = 1000, widthCm = 840, lengthCm = 1180, waveGold = 40,
                petPool = new[] { "cat", "fox", "dog" }, choiceAfter = new[] { 2, 4, 6, 8 },
                waves = new WaveDef[WaveBudget.Length]
            };
            for (int i = 0; i < stage.waves.Length; i++) stage.waves[i] = BuildWave(town, i + 1, defense);
            return stage;
        }

        static WaveDef BuildWave(TownDef town, int wave, bool defense)
        {
            int budget = WaveBudget[wave - 1];
            if (town.id % 5 == 0 && (wave == 5 || wave == 10)) budget += wave == 5 ? 2 : 5;
            // Counterattacks favour fast raiders and shorter salvos. No extra spawns outside this table:
            // scouting, rewards, kill validation and checkpoint replay all consume these exact groups.
            if (defense && wave > 4) budget -= 2;
            int darts = (budget * town.dartShare + 100) / 200;
            int lids = (budget * town.lidShare + 150) / 300;
            if (defense && wave > 1)
            {
                if (lids > 0) lids--;
                darts++;
            }
            if (wave % 3 == 1 && lids > 0) lids--; // a bean rush, then a dash, then a shell escort
            if (wave % 3 == 2 && darts * 2 + lids * 3 + 2 < budget) darts++;
            int beans = budget - darts * 2 - lids * 3;

            var groups = new List<SpawnGroup>(4);
            void Add(string id, int count, int start, int end)
            {
                if (count == 0) return;
                int interval = count == 1 ? 0 : ((end - start) / (count - 1) + 25) / 50 * 50;
                groups.Add(new SpawnGroup { enemyId = id, count = count, startMs = start, intervalMs = interval });
            }

            int last = defense ? 7300 : 8500;
            switch ((town.id - 1) / 5)
            {
                case 0: // Orchard: pods of beans behind a shell screen.
                    Add("lid", lids, 0, 5000);
                    Add("bean", beans, 0, last);
                    Add("dart", darts, 2100, last);
                    break;
                case 1: // Delta: a fast tide, then the armoured ferry.
                    Add("dart", darts, 0, 4400);
                    Add("bean", beans, 0, last);
                    Add("lid", lids, 3200, last);
                    break;
                case 2: // Ridge: compressed columns crossing the ropeway.
                    Add("lid", lids, 0, 5400);
                    Add("bean", beans, 1000, 5200);
                    Add("dart", darts, 3800, last);
                    break;
                case 3: // Canyon: two distinct flanking runs.
                    Add("dart", (darts + 1) / 2, 0, 2500);
                    Add("lid", lids, 0, 5800);
                    Add("bean", beans, 1000, last);
                    Add("dart", darts / 2, 5000, last);
                    break;
                case 4: // Snowline: catch the sleds at the rear of the convoy.
                    Add("bean", beans, 0, 6100);
                    Add("lid", lids, 0, 5300);
                    Add("dart", darts, 4600, last);
                    break;
                default: // Peaks: a shield column, then a sprint through the gaps.
                    if (town.id == 30 && wave == 10 && !defense)
                    {
                        Add("dart", darts, 0, 2600);
                        Add("lid", lids, 2600, 5400);
                        Add("bean", beans, 5600, last);
                    }
                    else
                    {
                        Add("lid", lids, 0, 4400);
                        Add("dart", darts, 2300, last);
                        Add("bean", beans, 0, last);
                    }
                    break;
            }
            return new WaveDef { number = wave, groups = groups.ToArray() };
        }
    }
}
