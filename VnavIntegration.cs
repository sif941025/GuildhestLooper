using System.Numerics;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Services;

namespace GuildhestLooper;

internal sealed class VnavIntegration
{
    private readonly IPluginLog log;
    private readonly ICallGateSubscriber<bool> navIsReady;
    private readonly ICallGateSubscriber<Vector3, bool, float, bool> moveCloseTo;
    private readonly ICallGateSubscriber<bool> pathIsRunning;
    private readonly ICallGateSubscriber<bool> pathfindInProgress;
    private readonly ICallGateSubscriber<object> pathStop;

    private bool ownsMovement;
    private bool stopWhenPathfindCompletes;

    public bool IsAvailable { get; }
    public bool IsOwnedMovement => ownsMovement;
    public string Status { get; private set; } = "Checking vnavmesh...";

    public VnavIntegration(IDalamudPluginInterface pluginInterface, IPluginLog log)
    {
        this.log = log;
        navIsReady = pluginInterface.GetIpcSubscriber<bool>("vnavmesh.Nav.IsReady");
        moveCloseTo = pluginInterface.GetIpcSubscriber<Vector3, bool, float, bool>("vnavmesh.SimpleMove.PathfindAndMoveCloseTo");
        pathIsRunning = pluginInterface.GetIpcSubscriber<bool>("vnavmesh.Path.IsRunning");
        pathfindInProgress = pluginInterface.GetIpcSubscriber<bool>("vnavmesh.SimpleMove.PathfindInProgress");
        pathStop = pluginInterface.GetIpcSubscriber<object>("vnavmesh.Path.Stop");

        IsAvailable = navIsReady.HasFunction && moveCloseTo.HasFunction &&
                      pathIsRunning.HasFunction && pathfindInProgress.HasFunction &&
                      pathStop.HasAction;
        RefreshStatus();
    }

    public bool IsNavmeshReady
    {
        get
        {
            if (!IsAvailable)
                return false;
            try
            {
                var ready = navIsReady.InvokeFunc();
                Status = ready ? "Loaded — navmesh ready" : "Loaded — waiting for duty navmesh";
                return ready;
            }
            catch (Exception ex)
            {
                Status = "IPC error checking navmesh readiness";
                log.Warning(ex, "VNAV navmesh readiness check failed.");
                return false;
            }
        }
    }

    public bool IsMoving => IsPathfinding || IsPathRunning;

    private bool IsPathfinding
    {
        get
        {
            try { return pathfindInProgress.InvokeFunc(); }
            catch (Exception ex) { log.Debug(ex, "VNAV pathfinding status query failed."); return false; }
        }
    }

    private bool IsPathRunning
    {
        get
        {
            try { return pathIsRunning.InvokeFunc(); }
            catch (Exception ex) { log.Debug(ex, "VNAV path-running status query failed."); return false; }
        }
    }

    public void RefreshStatus()
    {
        if (!IsAvailable)
        {
            Status = "vnavmesh is not loaded or its movement IPC is unavailable";
            return;
        }

        _ = IsNavmeshReady;
    }

    public bool TryMoveCloseTo(Vector3 destination, float range, out string message)
    {
        message = string.Empty;
        if (!IsAvailable)
        {
            message = "vnavmesh is not loaded or its movement IPC is unavailable.";
            return false;
        }

        if (!IsNavmeshReady)
        {
            message = "vnavmesh navmesh is still loading for this duty.";
            return false;
        }

        if (IsMoving)
        {
            message = "vnavmesh is already executing another route.";
            return false;
        }

        try
        {
            if (!moveCloseTo.InvokeFunc(destination, false, range))
            {
                message = "vnavmesh rejected the pathfinding request.";
                Status = message;
                return false;
            }

            ownsMovement = true;
            stopWhenPathfindCompletes = false;
            Status = "Pathfinding and moving to Boss";
            message = $"VNAV pathfinding started (stop range {range:F1}y).";
            return true;
        }
        catch (Exception ex)
        {
            message = $"vnavmesh IPC failed: {ex.Message}";
            Status = message;
            log.Warning(ex, "Could not start VNAV boss approach.");
            return false;
        }
    }

    public void RequestStop()
    {
        if (!ownsMovement)
            return;

        stopWhenPathfindCompletes = true;
        StopWhenSafe();
    }

    public void Tick()
    {
        if (stopWhenPathfindCompletes)
            StopWhenSafe();
    }

    private void StopWhenSafe()
    {
        if (!ownsMovement || IsPathfinding)
            return;

        try
        {
            if (IsPathRunning)
                pathStop.InvokeAction();
        }
        catch (Exception ex)
        {
            log.Warning(ex, "Could not stop the VNAV path owned by Guildhest Looper.");
        }

        ownsMovement = false;
        stopWhenPathfindCompletes = false;
        Status = "VNAV approach stopped";
    }

    public void ForgetOwnedMovement()
    {
        ownsMovement = false;
        stopWhenPathfindCompletes = false;
    }
}
