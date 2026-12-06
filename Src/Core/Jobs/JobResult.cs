using System.Collections.Generic;

namespace ShutdownTool
{
    /// <summary>
    /// v20 Phase 0：统一任务结果。后续媒体/系统任务都返回这个结构，不直接弹窗。
    /// </summary>
    internal sealed class JobResult
    {
        public bool Ok;
        public string ErrorCode = "";
        public string Message = "";
        public string Detail = "";
        public bool Retryable;
        public List<string> Artifacts = new List<string>();

        public static JobResult Success(string message)
        {
            JobResult r = new JobResult();
            r.Ok = true;
            r.Message = message ?? "";
            return r;
        }

        public static JobResult Fail(string code, string message, string detail, bool retryable)
        {
            JobResult r = new JobResult();
            r.Ok = false;
            r.ErrorCode = code ?? "";
            r.Message = message ?? "";
            r.Detail = detail ?? "";
            r.Retryable = retryable;
            return r;
        }
    }
}
