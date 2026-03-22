using System.IO;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ExHyperV.Models;
using ExHyperV.Services;
using System.Windows;

namespace ExHyperV.ViewModels
{
    public partial class DiskManagementViewModel : ObservableObject
    {
        private readonly VmStorageService _storageService;

        [ObservableProperty]
        private bool _isScanning;

        [ObservableProperty]
        private double _totalOrphanSizeGB;

        public ObservableCollection<OrphanDiskInfo> OrphanDisks { get; } = new();

        public DiskManagementViewModel()
        {
            _storageService = new VmStorageService();
        }

        [RelayCommand]
        public async Task ScanAsync()
        {
            if (IsScanning) return;
            
            IsScanning = true;
            OrphanDisks.Clear();
            TotalOrphanSizeGB = 0;

            try
            {
                // 获取 Hyper-V 默认虚拟硬盘目录
                var defaultPath = await HyperVEnvironmentService.GetDefaultVirtualHardDiskPathAsync();
                var scanPaths = new List<string>();
                
                if (!string.IsNullOrWhiteSpace(defaultPath) && System.IO.Directory.Exists(defaultPath))
                {
                    scanPaths.Add(defaultPath);
                }

                // 添加 ProgramData 下的 Hyper-V 目录
                var programDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Microsoft", "Windows", "Hyper-V");
                if (System.IO.Directory.Exists(programDataPath) && !scanPaths.Contains(programDataPath, StringComparer.OrdinalIgnoreCase))
                {
                    scanPaths.Add(programDataPath);
                }

                if (scanPaths.Count == 0)
                {
                    System.Windows.MessageBox.Show("未找到有效的 Hyper-V 虚拟硬盘存储目录。请在设置中检查路径。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                // 执行扫描
                var results = await _storageService.GetOrphanDisksAsync(scanPaths.ToArray());

                foreach (var disk in results)
                {
                    OrphanDisks.Add(disk);
                }

                TotalOrphanSizeGB = Math.Round(results.Sum(d => d.SizeGB), 2);
            }
            catch (Exception ex)
            {
                // 写入本地文件
                System.IO.File.WriteAllText("disk_scan_error.log", ex.ToString());
                // 打印到控制台
                Console.WriteLine($"[DiskScan] CRITICAL ERROR: {ex}");
                
                System.Windows.MessageBox.Show($"扫描过程中出现错误: {ex.Message}\n详情已保存至 disk_scan_error.log", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsScanning = false;
            }
        }

        [RelayCommand]
        private void DeleteDisk(OrphanDiskInfo disk)
        {
            if (disk == null) return;

            var result = System.Windows.MessageBox.Show($"确定要将此磁盘移入回收站吗？\n\n路径: {disk.Path}", "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    _storageService.DeleteDiskToRecycleBin(disk.Path);
                    OrphanDisks.Remove(disk);
                    TotalOrphanSizeGB = Math.Round(OrphanDisks.Sum(d => d.SizeGB), 2);
                }
                catch (Exception ex)
                {
                    System.Windows.MessageBox.Show($"删除失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        [RelayCommand]
        private void CleanAll()
        {
            var unlockDisks = OrphanDisks.Where(d => !d.IsLocked).ToList();
            if (!unlockDisks.Any()) return;

            var result = System.Windows.MessageBox.Show($"确定要将所有未锁定的 {unlockDisks.Count} 个僵尸磁盘移入回收站吗？", "一键清理", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result == MessageBoxResult.Yes)
            {
                int count = 0;
                foreach (var disk in unlockDisks)
                {
                    try
                    {
                        _storageService.DeleteDiskToRecycleBin(disk.Path);
                        OrphanDisks.Remove(disk);
                        count++;
                    }
                    catch { }
                }
                TotalOrphanSizeGB = Math.Round(OrphanDisks.Sum(d => d.SizeGB), 2);
                System.Windows.MessageBox.Show($"清理完成，共移除了 {count} 个文件。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
    }
}
