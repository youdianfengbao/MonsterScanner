using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Plugin.Services;

namespace MonsterScanner;

public record TrackedMonster(ulong GameObjectId, string Name, Vector3 Position);

public class Scanner : IDisposable
{
    private readonly Config _config;
    private readonly Navigator _navigator = new();
    private DateTime _lastScanTime = DateTime.MinValue;

    public List<TrackedMonster> Monsters { get; } = [];
    public HashSet<string> TargetNames { get; private set; } = new();
    public bool IsScanning { get; private set; }

    public Scanner(Config config)
    {
        _config = config;
        Service.Framework.Update += OnFrameworkUpdate;
    }

    public void Start(IEnumerable<string> names)
    {
        var list = names
            .Select(n => n?.Trim() ?? string.Empty)
            .Where(n => !string.IsNullOrEmpty(n))
            .Distinct()
            .ToList();
        if (list.Count == 0) return;
        TargetNames = new HashSet<string>(list);
        IsScanning = true;
        lock (Monsters) { Monsters.Clear(); }
        Service.Log.Info($"MonsterScanner 开始扫描: {string.Join(", ", TargetNames)}");
    }

    public void Stop()
    {
        IsScanning = false;
        _navigator.Stop();
        Service.Log.Info("MonsterScanner 停止扫描");
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
        _navigator.Update();   // 始终更新导航（发送命令 + 卡死检测）

        if (!IsScanning) return;

        // 扫描间隔节流
        if (_config.ScanIntervalMs > 0)
        {
            var now = DateTime.UtcNow;
            if ((now - _lastScanTime).TotalMilliseconds < _config.ScanIntervalMs)
                return;
            _lastScanTime = now;
        }

        Scan();
    }

    private void Scan()
    {
        if (TargetNames.Count == 0) return;

        // 收集当前对象表中所有 BattleNpc 的 GameObjectId
        var currentObjectIds = new HashSet<ulong>();

        foreach (var obj in Service.Objects)
        {
            if (obj == null) continue;
            if (obj.ObjectKind != ObjectKind.BattleNpc) continue;
            var objName = obj.Name.ToString();
            if (!TargetNames.Contains(objName)) continue;

            var id = obj.GameObjectId;
            currentObjectIds.Add(id);

            var pos = obj.Position;

            lock (Monsters)
            {
                var existing = Monsters.FindIndex(m => m.GameObjectId == id);
                if (existing < 0)
                {
                    // 新发现的怪物
                    Monsters.Add(new TrackedMonster(id, objName, pos));
                    Service.Log.Info($"发现怪物: {objName} GameObjectId={id:X8} ({pos.X:F1}, {pos.Y:F1}, {pos.Z:F1})");
                }
                else
                {
                    // 更新位置（怪物可能在移动）
                    Monsters[existing] = Monsters[existing] with { Position = pos };
                }
            }
        }

        // 清除已消失/被击杀的怪物
        lock (Monsters)
        {
            Monsters.RemoveAll(m => !currentObjectIds.Contains(m.GameObjectId));
        }
    }

    /// <summary>手动删除条目（UI 删除按钮）</summary>
    public void RemoveAt(int index)
    {
        lock (Monsters)
        {
            if (index < 0 || index >= Monsters.Count) return;
            var removed = Monsters[index];
            Monsters.RemoveAt(index);
            Service.Log.Info($"手动删除: {removed.Name} GameObjectId={removed.GameObjectId:X8}");
        }
    }

    /// <summary>飞行导航到指定位置（/vnav flyto）</summary>
    public void GoToFly(Vector3 pos)
    {
        Service.Log.Info($"FlyTo: ({pos.X:F1}, {pos.Y:F1}, {pos.Z:F1})");
        _navigator.FlyTo(pos);
    }

    /// <summary>步行导航到指定位置（/vnav moveto）</summary>
    public void GoToWalk(Vector3 pos)
    {
        Service.Log.Info($"WalkTo: ({pos.X:F1}, {pos.Y:F1}, {pos.Z:F1})");
        _navigator.WalkTo(pos);
    }

    public void Dispose()
    {
        Service.Framework.Update -= OnFrameworkUpdate;
        Stop();
        _navigator.Dispose();
    }
}
