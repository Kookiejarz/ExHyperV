using System;

namespace ExHyperV.Models
{
    public class OrphanDiskInfo
    {
        public string Path { get; set; } = string.Empty;
        public double SizeGB { get; set; }
        public DateTime LastWriteTime { get; set; }
        public bool IsLocked { get; set; }
        
        // 用于 UI 显示
        public string FileName => System.IO.Path.GetFileName(Path);
        public string Folder => System.IO.Path.GetDirectoryName(Path) ?? string.Empty;
    }
}
