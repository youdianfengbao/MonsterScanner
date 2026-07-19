using System.Numerics;

namespace MonsterScanner;

public class Navigator : IDisposable
{
    private Vector3 _targetPosition;
    private bool _isActive;
    private bool _isWalking;
    private bool _commandSent;
    private DateTime _startTime;

    public Vector3 TargetPosition => _targetPosition;
    public bool IsActive => _isActive;
    public bool IsWalking => _isWalking;

    public bool FlyTo(Vector3 position)
    {
        if (_isActive && !_isWalking && DistanceSquared(_targetPosition, position) < 1.0f)
            return true;

        Stop();
        _targetPosition = position;
        _isWalking = false;
        _isActive = true;
        _startTime = DateTime.Now;
        return true;
    }

    public bool WalkTo(Vector3 position)
    {
        if (_isActive && _isWalking && DistanceSquared(_targetPosition, position) < 1.0f)
            return true;

        Stop();
        _targetPosition = position;
        _isWalking = true;
        _isActive = true;
        _startTime = DateTime.Now;
        return true;
    }

    public void Update()
    {
        if (!_isActive) return;

        if (!_commandSent)
        {
            var cmd = _isWalking
                ? $"/vnav moveto {_targetPosition.X} {_targetPosition.Y} {_targetPosition.Z}"
                : $"/vnav flyto {_targetPosition.X} {_targetPosition.Y} {_targetPosition.Z}";
            ExecuteCommand(cmd);
            _commandSent = true;
        }
    }

    public bool HasArrived(float arrivalDistance)
    {
        if (!_isActive) return false;

        var playerPos = GetPlayerPosition();
        if (playerPos == null) return false;

        var distSq = DistanceSquared(playerPos.Value, _targetPosition);
        return distSq <= arrivalDistance * arrivalDistance;
    }

    public void Stop()
    {
        if (_isActive)
        {
            ExecuteCommand("/vnav stop");
            _isActive = false;
            _commandSent = false;
        }
    }

    public void Dispose()
    {
        Stop();
    }

    private static unsafe void ExecuteCommand(string command)
    {
        Service.Log.Info($"Navigator 执行: {command}");
        var utf8 = FFXIVClientStructs.FFXIV.Client.System.String.Utf8String.FromString(command);
        FFXIVClientStructs.FFXIV.Client.UI.UIModule.Instance()->ProcessChatBoxEntry(utf8);
        utf8->Dtor();
        FFXIVClientStructs.FFXIV.Client.System.Memory.IMemorySpace.Free(utf8);
    }

    private static Vector3? GetPlayerPosition()
    {
        var player = Service.Objects.LocalPlayer;
        return player?.Position;
    }

    private static float DistanceSquared(Vector3 a, Vector3 b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        var dz = a.Z - b.Z;
        return dx * dx + dy * dy + dz * dz;
    }
}
