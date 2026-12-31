using System;
using System.Numerics;
using System.Threading.Tasks;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using MeshStatus = (uint TerritoryId, bool GroundReady, bool FlightReady, bool JumpsReady, bool IsBuilding, float Progress);

namespace AutoKeyboundBrawler.Core.Ipc;

// MappingTheRealm runs one route at a time for every plugin, and a stopped route keeps its slot until it has wound down.
// Callers start a walk only while IsRunning is false.
internal sealed class NavmeshIpc
{
    private const string MeshStatusFailed = "MappingTheRealm GetMeshStatus failed";

    private const string IsMovingFailed = "MappingTheRealm IsMoving failed";

    private const string IsPathingFailed = "MappingTheRealm IsPathing failed";

    private const string MoveFailed = "MappingTheRealm MoveTo failed";

    private const string StopFailed = "MappingTheRealm Stop failed";

    private readonly ICallGateSubscriber<MeshStatus> getMeshStatus;

    private readonly ICallGateSubscriber<bool> isMoving;

    private readonly ICallGateSubscriber<bool> isPathing;

    private readonly ICallGateSubscriber<Vector3, bool, Task> moveTo;

    private readonly ICallGateSubscriber<object> stop;

    private readonly Func<MeshStatus> meshStatusCall;

    private readonly Func<bool> isMovingCall;

    private readonly Func<bool> isPathingCall;

    private readonly Action stopCall;

    public bool Available => moveTo.HasFunction;

    public NavmeshIpc(IDalamudPluginInterface pluginInterface)
    {
        getMeshStatus = pluginInterface.GetIpcSubscriber<MeshStatus>("MappingTheRealm.GetMeshStatus");
        isMoving = pluginInterface.GetIpcSubscriber<bool>("MappingTheRealm.IsMoving");
        isPathing = pluginInterface.GetIpcSubscriber<bool>("MappingTheRealm.IsPathing");
        moveTo = pluginInterface.GetIpcSubscriber<Vector3, bool, Task>("MappingTheRealm.MoveTo");
        stop = pluginInterface.GetIpcSubscriber<object>("MappingTheRealm.Stop");
        meshStatusCall = getMeshStatus.InvokeFunc;
        isMovingCall = isMoving.InvokeFunc;
        isPathingCall = isPathing.InvokeFunc;
        stopCall = stop.InvokeAction;
    }

    public bool IsReady()
    {
        var status = IpcGate.Invoke(getMeshStatus.HasFunction, meshStatusCall, default, MeshStatusFailed);
        return status.GroundReady || status.FlightReady;
    }

    // True while any route is queued, running or winding down, or anything else is walking the character along a path.
    public bool IsRunning() => IpcGate.Invoke(isMoving.HasFunction, isMovingCall, fallback: false, IsMovingFailed) || IpcGate.Invoke(isPathing.HasFunction, isPathingCall, fallback: false, IsPathingFailed);

    // The walk ends on arrival, on Stop or on failure; a failed one shows up as IsRunning turning false short of the target.
    public bool MoveTo(Vector3 destination)
    {
        var route = IpcGate.Invoke<Task?>(moveTo.HasFunction, () => moveTo.InvokeFunc(destination, arg2: false), null, MoveFailed);
        route?.ContinueWith(static task => _ = task.Exception, TaskContinuationOptions.OnlyOnFaulted);
        return route != null;
    }

    public void Stop() => IpcGate.Run(stop.HasAction, stopCall, StopFailed);
}
