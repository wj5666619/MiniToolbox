using System;

namespace ShutdownTool
{
    /// <summary>
    /// v20 Phase 0：核心骨架初始化。只在启动时挂服务，不改变现有页面行为。
    /// </summary>
    internal static class CoreBootstrap
    {
        static bool inited;

        public static bool Inited { get { return inited; } }

        public static void Init(string baseDir)
        {
            if (inited) return;
            ProjectStore.Init(baseDir);
            JobEngine.Init(baseDir);
            ModuleRegistry.RegisterBuiltins();
            ModuleRegistry.InitAll(baseDir);
            inited = true;
            try
            {
                Diag.Info("v20 核心骨架已初始化："
                    + ModuleRegistry.Snapshot().Count + " 个模块描述，"
                    + "工程目录 " + ProjectStore.Root);
            }
            catch (Exception ex) { Diag.Swallow("CoreBootstrap.Log", ex); }
        }

        public static void Shutdown()
        {
            if (!inited) return;
            try { JobEngine.Shutdown(); } catch (Exception ex) { Diag.Swallow("CoreBootstrap.JobShutdown", ex); }
            try { ModuleRegistry.ShutdownAll(); } catch (Exception ex) { Diag.Swallow("CoreBootstrap.ModuleShutdown", ex); }
            inited = false;
        }
    }
}
