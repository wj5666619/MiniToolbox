using System;

namespace ShutdownTool
{
    // v19.24：首启三问的答案只落在本机 配置.json，用来决定首页场景卡的顺序与体检重点。
    // 不联网、不上传，也不改变任何系统设置。
    static class BeginnerProfile
    {
        public const int LEVEL_NOVICE = 0;
        public const int LEVEL_COMFORT = 1;
        public const int LEVEL_TECH = 2;

        public const int GOAL_OFFICE = 0;
        public const int GOAL_GAME = 1;
        public const int GOAL_FAMILY = 2;
        public const int GOAL_SHOP = 3;

        public const int PAIN_DISK = 0;
        public const int PAIN_INSTALL = 1;
        public const int PAIN_NETWORK = 2;
        public const int PAIN_CHECK = 3;

        public static int Level { get { return Cfg.GetInt("beginner.level", LEVEL_NOVICE); } }
        public static int Goal { get { return Cfg.GetInt("beginner.goal", GOAL_OFFICE); } }
        public static int Pain { get { return Cfg.GetInt("beginner.pain", PAIN_CHECK); } }

        public static bool HasProfile
        {
            get
            {
                try { return Cfg.Get("beginner.level", "").Trim().Length > 0; }
                catch { return false; }
            }
        }

        public static void Save(int level, int goal, int pain)
        {
            try
            {
                Cfg.Set("beginner.level", Normalize(level, 3));
                Cfg.Set("beginner.goal", Normalize(goal, 4));
                Cfg.Set("beginner.pain", Normalize(pain, 4));
                Cfg.Set("beginner.savedAt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            }
            catch (Exception dgBp1) { Diag.Swallow("BeginnerProfile.cs:save", dgBp1); }
        }

        static int Normalize(int v, int count)
        {
            if (v < 0) return 0;
            if (v >= count) return count - 1;
            return v;
        }

        // 场景编号：0 新机开荒 / 1 C 盘满了 / 2 软件装不上 / 3 网络连不上
        // 痛点放在第一张，其余按“先看整体，再查具体”的顺序。
        public static int[] ScenarioOrder()
        {
            int p = Normalize(Pain, 4);
            if (p == PAIN_DISK) return new int[] { 1, 0, 2, 3 };
            if (p == PAIN_INSTALL) return new int[] { 2, 0, 1, 3 };
            if (p == PAIN_NETWORK) return new int[] { 3, 0, 1, 2 };
            return new int[] { 0, 1, 2, 3 };
        }

        public static int FocusForScenario(int scenario)
        {
            // 体检重点：0 全机 / 1 C 盘 / 2 安装 / 3 网络
            if (scenario == 1) return 1;
            if (scenario == 2) return 2;
            if (scenario == 3) return 3;
            return 0;
        }

        public static string LevelLabel()
        {
            if (Level == LEVEL_NOVICE) return Lang.T("完全新手", "Just starting");
            if (Level == LEVEL_COMFORT) return Lang.T("会装软件", "Comfortable");
            return Lang.T("能自己排障", "Troubleshooter");
        }

        public static string PainLabel()
        {
            int p = Normalize(Pain, 4);
            if (p == PAIN_DISK) return Lang.T("C 盘空间", "C: drive space");
            if (p == PAIN_INSTALL) return Lang.T("软件安装", "App install");
            if (p == PAIN_NETWORK) return Lang.T("网络连接", "Network");
            return Lang.T("先做一次体检", "A first check-up");
        }
    }
}


