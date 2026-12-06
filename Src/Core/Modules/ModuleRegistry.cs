using System;
using System.Collections.Generic;

namespace ShutdownTool
{
    /// <summary>
    /// v20 Phase 0：编译期模块注册表。只登记模块边界，不加载第三方 DLL。
    /// 现有功能继续按原方式运行；后续模块迁移时再挂 IModule / IToolProvider。
    /// </summary>
    internal static class ModuleRegistry
    {
        internal sealed class Descriptor
        {
            public readonly string Id;
            public readonly string Name;
            public readonly int Order;
            public readonly string[] Requires;
            public readonly string[] Capabilities;
            public readonly string DataDir;

            public Descriptor(string id, string name, int order, string[] requires, string[] capabilities, string dataDir)
            {
                Id = id ?? "";
                Name = name ?? "";
                Order = order;
                Requires = requires ?? new string[0];
                Capabilities = capabilities ?? new string[0];
                DataDir = dataDir ?? "";
            }

            public bool Enabled
            {
                get
                {
                    if (Id.Length == 0) return false;
                    try
                    {
                        string[] disabled = Policy.Disabled;
                        for (int i = 0; i < disabled.Length; i++)
                            if (string.Equals(disabled[i], Id, StringComparison.OrdinalIgnoreCase)) return false;
                    }
                    catch { }
                    return true;
                }
            }
        }

        internal interface IModule
        {
            string Id { get; }
            string Name { get; }
            void Init(ModuleContext ctx);
            void Shutdown();
        }

        static readonly object gate = new object();
        static readonly List<Descriptor> descriptors = new List<Descriptor>();
        static readonly List<IModule> modules = new List<IModule>();
        static bool builtinsRegistered;

        public static void RegisterBuiltins()
        {
            lock (gate)
            {
                if (builtinsRegistered) return;
                builtinsRegistered = true;

                Add(new Descriptor("core.shell", "主窗与导航", 0,
                    new string[0], new string[] { "ReadUserFiles", "WriteUserFiles" }, "config"));
                Add(new Descriptor("core.runtime", "组件运行时", 1,
                    new string[] { "core.shell" }, new string[] { "Network", "ExternalProcess" }, "components"));
                Add(new Descriptor("engine.media", "D3 媒体流水线", 10,
                    new string[] { "core.shell", "core.runtime" },
                    new string[] { "ReadUserFiles", "WriteUserFiles", "Network", "ExternalProcess" }, "projects/media"));
                Add(new Descriptor("engine.system", "D1 系统治理", 11,
                    new string[] { "core.shell" },
                    new string[] { "RegistryUser", "RegistryMachine", "ServiceControl", "TaskScheduler" }, "projects/system"));
                Add(new Descriptor("module.data", "数据工具", 20,
                    new string[] { "core.shell" }, new string[] { "ReadUserFiles", "WriteUserFiles" }, "projects/data"));
                Add(new Descriptor("module.desktop", "桌面工具", 21,
                    new string[] { "core.shell" }, new string[] { "ReadUserFiles", "WriteUserFiles" }, "config/desktop"));
                Add(new Descriptor("module.steam", "Steam 工具", 22,
                    new string[] { "core.shell" }, new string[] { "Network", "ReadUserFiles" }, "cache/steam"));
                Add(new Descriptor("module.hub", "资源中枢", 23,
                    new string[] { "core.shell", "core.runtime" }, new string[] { "Network", "ExternalProcess" }, "cache/hub"));
                Add(new Descriptor("module.mobile", "移动桥接", 24,
                    new string[] { "core.shell" }, new string[] { "Network", "ExternalProcess" }, "config/mobile"));
                Add(new Descriptor("module.ai", "本地 AI", 25,
                    new string[] { "core.shell" }, new string[] { "ReadUserFiles", "ExternalProcess" }, "models/ai"));
                Add(new Descriptor("module.beginner", "新手引导", 26,
                    new string[] { "core.shell" }, new string[] { "ReadUserFiles", "WriteUserFiles" }, "config/beginner"));
                Add(new Descriptor("legacy.tools", "旧工具站", 90,
                    new string[] { "core.shell" }, new string[] { "ReadUserFiles" }, "legacy/tools"));
            }
        }

        static void Add(Descriptor d)
        {
            if (d == null || d.Id.Length == 0) return;
            for (int i = 0; i < descriptors.Count; i++)
                if (string.Equals(descriptors[i].Id, d.Id, StringComparison.OrdinalIgnoreCase)) return;
            descriptors.Add(d);
        }

        public static void Register(IModule module)
        {
            if (module == null) return;
            lock (gate)
            {
                for (int i = 0; i < modules.Count; i++)
                    if (string.Equals(modules[i].Id, module.Id, StringComparison.OrdinalIgnoreCase)) return;
                modules.Add(module);
            }
        }

        public static List<Descriptor> Snapshot()
        {
            lock (gate)
            {
                List<Descriptor> list = new List<Descriptor>();
                for (int i = 0; i < descriptors.Count; i++) list.Add(descriptors[i]);
                return list;
            }
        }

        public static ModuleContext InitAll(string baseDir)
        {
            ModuleContext ctx = new ModuleContext(baseDir);
            RegisterBuiltins();
            lock (gate)
            {
                for (int i = 0; i < modules.Count; i++)
                {
                    IModule m = modules[i];
                    if (!IsEnabled(m.Id)) continue;
                    try { m.Init(ctx); }
                    catch (Exception ex) { Diag.Warn("模块初始化失败 " + m.Id + "：" + ex.Message); }
                }
            }
            return ctx;
        }

        public static void ShutdownAll()
        {
            lock (gate)
            {
                for (int i = modules.Count - 1; i >= 0; i--)
                {
                    try { modules[i].Shutdown(); }
                    catch (Exception ex) { Diag.Swallow("ModuleRegistry.Shutdown:" + modules[i].Id, ex); }
                }
            }
        }

        public static bool IsEnabled(string id)
        {
            if (id == null || id.Length == 0) return false;
            try
            {
                string[] disabled = Policy.Disabled;
                for (int i = 0; i < disabled.Length; i++)
                    if (string.Equals(disabled[i], id, StringComparison.OrdinalIgnoreCase)) return false;
            }
            catch { }
            return true;
        }
    }

    /// <summary>模块初始化上下文。Phase 0 只暴露基础目录，后续再挂服务。</summary>
    internal sealed class ModuleContext
    {
        public readonly string BaseDir;
        public readonly string ProjectRoot;

        public ModuleContext(string baseDir)
        {
            BaseDir = baseDir ?? "";
            ProjectRoot = BaseDir.Length > 0 ? System.IO.Path.Combine(BaseDir, "projects") : "";
        }

        public string Resolve(string relative)
        {
            if (relative == null || relative.Length == 0) return BaseDir;
            return System.IO.Path.Combine(BaseDir, relative);
        }
    }
}
