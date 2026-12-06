using System;
using System.Collections.Generic;

namespace ShutdownTool
{
    /// <summary>
    /// v20 Phase 1：媒体工程数据模型。先落数据边界，不接 UI。
    /// 工程文件使用 .pmproj，JSON 序列化，schema 便于后续升级。
    /// </summary>
    internal sealed class MediaProject
    {
        public int Schema { get; set; }
        public string Id { get; set; }
        public string Name { get; set; }
        public string CreatedAt { get; set; }
        public string UpdatedAt { get; set; }
        public List<MediaSource> Sources { get; set; }
        public List<MediaSegment> Segments { get; set; }
        public List<MediaOutput> Outputs { get; set; }
        public MediaSettings Settings { get; set; }

        public MediaProject()
        {
            Schema = 1;
            Id = "";
            Name = "";
            CreatedAt = "";
            UpdatedAt = "";
            Sources = new List<MediaSource>();
            Segments = new List<MediaSegment>();
            Outputs = new List<MediaOutput>();
            Settings = new MediaSettings();
        }
    }

    internal sealed class MediaSource
    {
        public string Id { get; set; }
        public string Path { get; set; }
        public string Kind { get; set; }
        public double Duration { get; set; }
        public long Size { get; set; }
        public string ProbedAt { get; set; }

        public MediaSource()
        {
            Id = "";
            Path = "";
            Kind = "";
            Duration = 0;
            Size = 0;
            ProbedAt = "";
        }
    }

    internal sealed class MediaSegment
    {
        public string Id { get; set; }
        public string SourceId { get; set; }
        public string Mode { get; set; }
        public double Start { get; set; }
        public double End { get; set; }
        public string OutputId { get; set; }
        public string Status { get; set; }

        public MediaSegment()
        {
            Id = "";
            SourceId = "";
            Mode = "copy";
            Start = 0;
            End = 0;
            OutputId = "";
            Status = "draft";
        }
    }

    internal sealed class MediaOutput
    {
        public string Id { get; set; }
        public string Path { get; set; }
        public string Kind { get; set; }
        public long Size { get; set; }
        public string Sha256 { get; set; }
        public string CreatedAt { get; set; }

        public MediaOutput()
        {
            Id = "";
            Path = "";
            Kind = "";
            Size = 0;
            Sha256 = "";
            CreatedAt = "";
        }
    }

    internal sealed class MediaSettings
    {
        public string OutputDir { get; set; }
        public string Naming { get; set; }
        public string Language { get; set; }
        public string Model { get; set; }

        public MediaSettings()
        {
            OutputDir = "";
            Naming = "{name}_{start}-{end}";
            Language = "auto";
            Model = "";
        }
    }
}
