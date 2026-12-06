using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace ShutdownTool
{
    /// <summary>
    /// v20 Phase 0：任务引擎骨架。负责状态机、线程、取消、进度和任务记录；
    /// 现有 TaskHub 继续作为控制中心的展示适配器，旧功能行为不变。
    /// </summary>
    internal static class JobEngine
    {
        internal sealed class Job
        {
            public string Id = "";
            public string ModuleId = "";
            public string Type = "";
            public string Title = "";
            public string Detail = "";
            public string State = "排队";
            public int Percent = -1;
            public int Risk;
            public string TaskHubId = "";
            public string ErrorCode = "";
            public string ErrorMessage = "";
            public DateTime Created = DateTime.Now;
            public DateTime Updated = DateTime.Now;
            public volatile bool Cancelled;

            public Job Clone()
            {
                Job j = new Job();
                j.Id = Id; j.ModuleId = ModuleId; j.Type = Type; j.Title = Title; j.Detail = Detail;
                j.State = State; j.Percent = Percent; j.Risk = Risk; j.TaskHubId = TaskHubId;
                j.ErrorCode = ErrorCode; j.ErrorMessage = ErrorMessage;
                j.Created = Created; j.Updated = Updated; j.Cancelled = Cancelled;
                return j;
            }
        }

        internal sealed class JobHandle
        {
            public readonly string Id;
            public readonly string TaskHubId;
            public JobHandle(string id, string taskHubId) { Id = id; TaskHubId = taskHubId; }
        }

        static readonly object gate = new object();
        static readonly Dictionary<string, Job> jobs = new Dictionary<string, Job>(StringComparer.OrdinalIgnoreCase);
        static string filePath = "";
        static int seq;
        static volatile bool shuttingDown;

        public static void Init(string baseDir)
        {
            shuttingDown = false;
            if (baseDir == null || baseDir.Length == 0) return;
            try
            {
                string dir = Path.Combine(baseDir, "jobs");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                filePath = Path.Combine(dir, "jobs.jsonl");
            }
            catch (Exception ex) { Diag.Swallow("JobEngine.Init", ex); }
        }

        public static JobHandle Start(string moduleId, string type, string title, string detail, int risk,
            Func<JobContext, JobResult> body)
        {
            if (shuttingDown) throw new InvalidOperationException("任务引擎正在退出");
            string id = "j" + DateTime.Now.ToString("HHmmss") + "-" + (++seq).ToString();
            Job job = new Job();
            job.Id = id;
            job.ModuleId = moduleId ?? "";
            job.Type = type ?? "";
            job.Title = title ?? "";
            job.Detail = detail ?? "";
            job.Risk = risk;
            job.State = "排队";
            job.TaskHubId = TaskHub.Start(type, title, detail);

            lock (gate) { jobs[id] = job; }
            Save();

            Thread t = new Thread(delegate ()
            {
                Run(job, body);
            });
            t.IsBackground = true;
            t.Name = "job-" + id;
            t.Start();
            return new JobHandle(id, job.TaskHubId);
        }

        static void Run(Job job, Func<JobContext, JobResult> body)
        {
            if (job == null) return;
            SetState(job, "进行中", job.Percent, job.Detail);
            JobResult result = null;
            try
            {
                JobContext ctx = new JobContext(job);
                if (body == null) result = JobResult.Fail("no_body", "任务没有执行体", "", false);
                else result = body(ctx);
            }
            catch (OperationCanceledException)
            {
                job.Cancelled = true;
                result = JobResult.Fail("cancelled", "已取消", "", false);
            }
            catch (Exception ex)
            {
                result = JobResult.Fail("unhandled", ex.Message, ex.ToString(), false);
            }

            if (result == null) result = JobResult.Fail("null_result", "任务没有返回结果", "", false);

            if (job.Cancelled)
            {
                SetState(job, "已取消", job.Percent, "用户取消");
                try { TaskHub.Cancel(job.TaskHubId, "用户取消"); } catch (Exception ex) { Diag.Swallow("JobEngine.Cancel", ex); }
            }
            else if (result.Ok)
            {
                SetState(job, "完成", 100, result.Message);
                try { TaskHub.Done(job.TaskHubId, result.Message); } catch (Exception ex) { Diag.Swallow("JobEngine.Done", ex); }
            }
            else
            {
                SetState(job, "失败", job.Percent, result.Message);
                job.ErrorCode = result.ErrorCode;
                job.ErrorMessage = result.Message;
                try { TaskHub.Fail(job.TaskHubId, result.Message); } catch (Exception ex) { Diag.Swallow("JobEngine.Fail", ex); }
            }
            Save();
        }

        public static void Progress(string id, int percent, string detail)
        {
            Job job = Find(id);
            if (job == null) return;
            if (percent < 0) percent = -1;
            if (percent > 100) percent = 100;
            lock (gate)
            {
                job.Percent = percent;
                if (detail != null) job.Detail = detail;
                job.Updated = DateTime.Now;
            }
            try { TaskHub.Progress(job.TaskHubId, percent, detail); } catch (Exception ex) { Diag.Swallow("JobEngine.Progress", ex); }
            Save();
        }

        public static void Cancel(string id, string reason)
        {
            Job job = Find(id);
            if (job == null) return;
            job.Cancelled = true;
            SetState(job, "取消中", job.Percent, reason ?? "用户取消");
            try { TaskHub.Cancel(job.TaskHubId, reason ?? "用户取消"); } catch (Exception ex) { Diag.Swallow("JobEngine.Cancel", ex); }
            Save();
        }

        public static List<Job> Snapshot()
        {
            List<Job> list = new List<Job>();
            lock (gate)
            {
                foreach (Job job in jobs.Values) list.Add(job.Clone());
            }
            return list;
        }

        public static int RunningCount()
        {
            int n = 0;
            lock (gate)
            {
                foreach (Job job in jobs.Values)
                    if (job.State == "排队" || job.State == "进行中" || job.State == "取消中") n++;
            }
            return n;
        }

        public static void ClearFinished()
        {
            lock (gate)
            {
                List<string> remove = new List<string>();
                foreach (KeyValuePair<string, Job> kv in jobs)
                {
                    string state = kv.Value.State;
                    if (state != "排队" && state != "进行中" && state != "取消中") remove.Add(kv.Key);
                }
                for (int i = 0; i < remove.Count; i++) jobs.Remove(remove[i]);
            }
            try { TaskHub.ClearFinished(); } catch (Exception ex) { Diag.Swallow("JobEngine.ClearFinished", ex); }
            Save();
        }

        public static void Shutdown()
        {
            shuttingDown = true;
            lock (gate)
            {
                foreach (Job job in jobs.Values)
                    if (job.State == "排队" || job.State == "进行中" || job.State == "取消中") job.Cancelled = true;
            }
            Save();
        }

        static Job Find(string id)
        {
            if (id == null || id.Length == 0) return null;
            lock (gate)
            {
                Job job;
                if (jobs.TryGetValue(id, out job)) return job;
            }
            return null;
        }

        static void SetState(Job job, string state, int percent, string detail)
        {
            if (job == null) return;
            lock (gate)
            {
                job.State = state ?? "";
                job.Percent = percent;
                if (detail != null) job.Detail = detail;
                job.Updated = DateTime.Now;
            }
        }

        static void Save()
        {
            if (filePath == null || filePath.Length == 0) return;
            try
            {
                List<Job> copy;
                lock (gate)
                {
                    copy = new List<Job>();
                    foreach (Job job in jobs.Values) copy.Add(job.Clone());
                }
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < copy.Count; i++)
                {
                    Job j = copy[i];
                    sb.Append(E(j.Id)).Append('|')
                      .Append(E(j.ModuleId)).Append('|')
                      .Append(E(j.Type)).Append('|')
                      .Append(E(j.Title)).Append('|')
                      .Append(E(j.State)).Append('|')
                      .Append(j.Percent).Append('|')
                      .Append(j.Risk).Append('|')
                      .Append(E(j.Detail)).Append('|')
                      .Append(j.Updated.ToString("yyyy-MM-dd HH:mm:ss"))
                      .Append("\r\n");
                }
                File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex) { Diag.Swallow("JobEngine.Save", ex); }
        }

        static string E(string s)
        {
            if (s == null) return "";
            return s.Replace("|", "/").Replace("\r", " ").Replace("\n", " ");
        }
    }
}
