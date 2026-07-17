using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.VRage.Core.EngineComponents;
using Keen.VRage.Core.Plugins;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Threading;

namespace ModdingToolkit.SE2;

public class ModdingToolkitPlugin : IPlugin
{
    public ModdingToolkitPlugin(PluginHost host)
    {
        host.OnBeforeEngineInstantiated += OnBeforeEngineInstantiated;
    }

    private static void OnBeforeEngineInstantiated(EngineBuilder engine)
    {
        engine.EntityBuilder.OnEntityAllocatedCallback += PostEngineInit;
    }

    private static void PostEngineInit(Entity engine)
    {
        // This callback is subscribed before GameApp's own PostEngineInit, so at this point
        // GameRuntimeDebugScreensComponent does not exist yet and would miss our entity. Deferring
        // to the continuation queue (start of first frame) lands it after the registrar listens.
        var coreScene = (GameCoreScene)engine.Scene.UserObject;
        SynchronizationContext.Current!.Queue.Enqueue(() =>
        {
            coreScene.Dynamic()
                .WithName("ModdingToolkit")
                .WithComponent<ModdingToolkitDebugScreen>()
                .BuildOne();
        });
    }
}
