using System.Collections.Generic;

namespace DarkFogAscendant
{
    internal sealed class HiveTech
    {
        public string Id;
        public string Name;
        public string Description;
        public int Tier;
        public double DataCost;
        public double MatterCost;
        public string[] Prerequisites;
    }

    internal static class Technologies
    {
        public static readonly List<HiveTech> All = new List<HiveTech>
        {
            new HiveTech { Id="chitin", Name="Chitin锻造 / Chitin forging", Description="孵化单位成本-10%，基地上限+100。", Tier=1, DataCost=20, MatterCost=150 },
            new HiveTech { Id="regeneration", Name="巢体再生 / Hive regeneration", Description="修复速度翻倍，基地每秒恢复生命。", Tier=1, DataCost=35, MatterCost=200, Prerequisites=new[]{"chitin"} },
            new HiveTech { Id="raider_breeding", Name="掠袭者孵化 / Raider breeding", Description="解锁廉价掠袭者群，提高单位容量。", Tier=1, DataCost=45, MatterCost=250, Prerequisites=new[]{"chitin"} },
            new HiveTech { Id="supply_web", Name="生物质网络 / Supply web", Description="所有地面基地物质产出+25%。", Tier=1, DataCost=60, MatterCost=350, Prerequisites=new[]{"regeneration"} },
            new HiveTech { Id="hive_expansion", Name="巢都扩建 / Hive expansion", Description="巢都等级上限提高，允许建立第二个巢都。", Tier=2, DataCost=120, MatterCost=800, Prerequisites=new[]{"supply_web","raider_breeding"} },
            new HiveTech { Id="relay_network", Name="中继网络 / Relay network", Description="解锁中继站；每个中继站提高单位容量与跨星投送。", Tier=2, DataCost=160, MatterCost=1000, Prerequisites=new[]{"hive_expansion"} },
            new HiveTech { Id="fire_seed", Name="火种 / Fire seed", Description="允许向伊卡洛斯殖民地发射火种，造成范围破坏。", Tier=2, DataCost=220, MatterCost=1400, Prerequisites=new[]{"relay_network"} },
            new HiveTech { Id="war_evolution", Name="战争演化 / War evolution", Description="单位战力+35%，攻击获取数据+50%。", Tier=2, DataCost=260, MatterCost=1600, Prerequisites=new[]{"fire_seed"} },
            new HiveTech { Id="interstellar_spawn", Name="星际孵化 / Interstellar spawn", Description="舰队航行速度提高，可远征任意已发现殖民地。", Tier=2, DataCost=300, MatterCost=1800, Prerequisites=new[]{"war_evolution"} },
            new HiveTech { Id="dyson_program", Name="戴森巢脑 / Dyson hive mind", Description="允许以母星巢都为基站建造戴森球。", Tier=3, DataCost=420, MatterCost=2600, Prerequisites=new[]{"interstellar_spawn"} },
            new HiveTech { Id="dyson_nodes", Name="奇点节点 / Singularity nodes", Description="解锁戴森球节点与框架的快速构建。", Tier=3, DataCost=520, MatterCost=3200, Prerequisites=new[]{"dyson_program"} },
            new HiveTech { Id="dyson_shell", Name="暗物质壳面 / Dark shell", Description="解锁壳面浇筑，提高戴森球能量产出。", Tier=3, DataCost=680, MatterCost=4200, Prerequisites=new[]{"dyson_nodes"} },
            new HiveTech { Id="energy_leech", Name="能量汲取 / Energy leech", Description="伊卡洛斯接收器向巢脑回流能量；戴森球产出+25%。", Tier=3, DataCost=800, MatterCost=5000, Prerequisites=new[]{"dyson_shell"} },
            new HiveTech { Id="galaxy_devourer", Name="银河吞噬者 / Galaxy devourer", Description="巢脑最终形态：资源产出、舰队战力和戴森能量全面提升。", Tier=3, DataCost=1200, MatterCost=8000, Prerequisites=new[]{"energy_leech"} }
        };

        public static HiveTech Get(string id)
        {
            for (int i = 0; i < All.Count; i++) if (All[i].Id == id) return All[i];
            return null;
        }

        public static bool PrerequisitesMet(HiveState state, HiveTech tech)
        {
            if (tech.Prerequisites == null) return true;
            for (int i = 0; i < tech.Prerequisites.Length; i++) if (!state.Has(tech.Prerequisites[i])) return false;
            return true;
        }
    }
}
