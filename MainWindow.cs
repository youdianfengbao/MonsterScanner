using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using System.Numerics;

namespace MonsterScanner;

public class MainWindow : Window, IDisposable
{
    private readonly Scanner _scanner;
    private readonly Config _config;
    private readonly List<string> _names = new();

    public MainWindow(Scanner scanner, Config config) : base("MonsterScanner###MonsterScanner")
    {
        _scanner = scanner;
        _config = config;
        if (_config.MonsterNames != null)
            _names.AddRange(_config.MonsterNames);
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(400, 300),
            MaximumSize = new Vector2(800, 600),
        };
    }

    public override void Draw()
    {
        // 输入区 - 多名称列表管理
        for (var i = 0; i < _names.Count; i++)
        {
            var name = _names[i];
            ImGui.PushID($"name{i}");
            ImGui.InputText("###name", ref name, 256);
            _names[i] = name;
            ImGui.PopID();

            ImGui.SameLine();
            if (ImGui.Button($"-###del{i}"))
            {
                _names.RemoveAt(i);
                break;
            }
        }

        if (ImGui.Button("+ 添加"))
            _names.Add("");

        ImGui.Separator();

        // 同步到配置，然后检查是否有有效名称
        SyncToConfig();

        if (!_scanner.IsScanning)
        {
            var hasNames = _config.MonsterNames.Count > 0;
            if (!hasNames) ImGui.BeginDisabled();
            if (ImGui.Button("开始") && hasNames)
            {
                _scanner.Start(_config.MonsterNames);
            }
            if (!hasNames) ImGui.EndDisabled();
        }
        else
        {
            if (ImGui.Button("停止"))
            {
                _scanner.Stop();
            }
        }

        ImGui.Separator();

        // 怪物列表 - 按距离排序
        var availHeight = ImGui.GetContentRegionAvail().Y - 30;
        if (ImGui.BeginChild("MonsterList", new Vector2(-1, availHeight), true))
        {
            var player = Service.Objects[0];
            List<TrackedMonster> snapshot;

            lock (_scanner.Monsters)
            {
                if (player != null)
                {
                    var ppos = player.Position;
                    snapshot = _scanner.Monsters
                        .OrderBy(m =>
                        {
                            float dx = m.Position.X - ppos.X;
                            float dz = m.Position.Z - ppos.Z;
                            return dx * dx + dz * dz;
                        })
                        .ToList();
                }
                else
                {
                    snapshot = _scanner.Monsters.ToList();
                }
            }

            for (var i = 0; i < snapshot.Count; i++)
            {
                var m = snapshot[i];
                var label = m.Name;

                if (player != null)
                {
                    var ppos = player.Position;
                    float dx = m.Position.X - ppos.X;
                    float dz = m.Position.Z - ppos.Z;
                    var dist = Math.Sqrt(dx * dx + dz * dz);
                    label += $"  距离: {dist:F1}m";
                }

                label += $"  ({m.Position.X:F1}, {m.Position.Y:F1}, {m.Position.Z:F1}) [ID:{m.GameObjectId:X8}]";

                ImGui.PushID(i);

                if (ImGui.SmallButton("前往"))
                    _scanner.GoToFly(m.Position);

                ImGui.SameLine();
                if (ImGui.SmallButton("走路"))
                    _scanner.GoToWalk(m.Position);

                ImGui.SameLine();
                if (ImGui.SmallButton("删除"))
                {
                    lock (_scanner.Monsters)
                    {
                        var idx = _scanner.Monsters.FindIndex(x => x.GameObjectId == m.GameObjectId);
                        if (idx >= 0)
                            _scanner.RemoveAt(idx);
                    }
                }

                ImGui.SameLine();
                ImGui.Text(label);

                ImGui.PopID();
            }
        }
        ImGui.EndChild();

        // 底部状态栏
        var status = _scanner.IsScanning
            ? $"扫描中: {_scanner.TargetNames.Count} 个目标  |  发现 {_scanner.Monsters.Count} 只"
            : "已停止";
        ImGui.TextDisabled(status);
    }

    private void SyncToConfig()
    {
        _config.MonsterNames = _names
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim())
            .Distinct()
            .ToList();
        _config.NotifyModified();
    }

    public void Dispose()
    {
        // WindowSystem 管理生命周期，无需额外清理
    }
}
