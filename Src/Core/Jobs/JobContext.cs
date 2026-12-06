using System;

namespace ShutdownTool
{
    /// <summary>
    /// v20 Phase 0：任务上下文。任务只通过这里报进度、检查取消，不直接碰 UI。
    /// </summary>
    internal sealed class JobContext
    {
        readonly JobEngine.Job job;

        internal JobContext(JobEngine.Job job)
        {
            this.job = job;
        }

        public string Id { get { return job == null ? "" : job.Id; } }
        public string ModuleId { get { return job == null ? "" : job.ModuleId; } }
        public bool IsCancelled { get { return job == null || job.Cancelled; } }

        public void Progress(int percent, string detail)
        {
            if (job == null) return;
            JobEngine.Progress(job.Id, percent, detail);
        }

        public void ThrowIfCancelled()
        {
            if (IsCancelled) throw new OperationCanceledException();
        }
    }
}
