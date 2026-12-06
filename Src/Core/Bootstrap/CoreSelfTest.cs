using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace ShutdownTool
{
    /// <summary>
    /// v20 Phase 0 内部自测：只验证 ProjectStore 原子读写、JobEngine 状态机，不启动 UI。
    /// 用法：小工具箱.exe /coretest
    /// </summary>
    internal static class CoreSelfTest
    {
        public static int Run()
        {
            string baseDir = Path.GetDirectoryName(System.Windows.Forms.Application.ExecutablePath);
            StringBuilder log = new StringBuilder();
            bool ok = true;
            try
            {
                Diag.Init(baseDir);
                Cfg.Load(baseDir);
                Policy.Load();
                TaskHub.Init(baseDir);
                CoreBootstrap.Init(baseDir);

                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["name"] = "phase0";
                payload["created"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                payload["version"] = 20;
                bool saved = ProjectStore.SaveObject("selftest/state.json", payload);
                Dictionary<string, object> loaded = ProjectStore.LoadObject<Dictionary<string, object>>("selftest/state.json", null);
                bool projectOk = saved && loaded != null && loaded.ContainsKey("name") && (loaded["name"] + "") == "phase0";
                log.AppendLine("ProjectStore=" + (projectOk ? "OK" : "FAIL"));
                if (!projectOk) ok = false;

                JobEngine.JobHandle handle = JobEngine.Start("core.shell", "自测", "核心任务引擎", "ProjectStore + JobEngine", 0,
                    delegate (JobContext ctx)
                    {
                        ctx.Progress(25, "四分之一");
                        Thread.Sleep(200);
                        ctx.Progress(75, "四分之三");
                        return JobResult.Success("核心任务引擎自测完成");
                    });

                string state = "";
                DateTime deadline = DateTime.Now.AddSeconds(5);
                while (DateTime.Now < deadline)
                {
                    List<JobEngine.Job> jobs = JobEngine.Snapshot();
                    for (int i = 0; i < jobs.Count; i++)
                    {
                        if (jobs[i].Id == handle.Id) { state = jobs[i].State; break; }
                    }
                    if (state == "完成" || state == "失败" || state == "已取消") break;
                    Thread.Sleep(100);
                }
                log.AppendLine("JobEngine=" + (state == "完成" ? "OK" : "FAIL") + " (" + state + ")");
                if (state != "完成") ok = false;
                log.AppendLine("Modules=" + ModuleRegistry.Snapshot().Count);
                log.AppendLine("ProjectRoot=" + ProjectStore.Root);
                log.AppendLine("Result=" + (ok ? "PASS" : "FAIL"));
            }
            catch (Exception ex)
            {
                ok = false;
                log.AppendLine("Exception=" + ex);
            }
            finally
            {
                try { CoreBootstrap.Shutdown(); } catch { }
            }

            try
            {
                File.WriteAllText(Path.Combine(baseDir, "_coretest.txt"), log.ToString(), new UTF8Encoding(false));
            }
            catch { }
            return ok ? 0 : 1;
        }
    }
}
