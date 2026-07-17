using System.Collections.Generic;
using Keen.Game2.Client.RuntimeSystems;
using Keen.Game2.Client.RuntimeSystems.CoreScenes;
using Keen.Game2.Simulation.RuntimeSystems;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.Game2.Simulation.RuntimeSystems.GameData;
using Keen.VRage.Core.EngineComponents;
using Keen.VRage.Core.Input;
using Keen.VRage.Core.Worlds;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.Input;
using Keen.VRage.Input.EngineComponents;
using Keen.VRage.Library.Diagnostics;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Keen.VRage.Library.Serialization;
using Keen.VRage.Library.Threading;
using Keen.VRage.Library.UI.PropertyInspector;

namespace ModdingToolkit.SE2;

[GenerateAccessors]
public partial class ModdingToolkitDebugScreen : CoreSceneComponent, IGameRuntimeDebugScreen, ITransitionListener
{
    [Service]
    private IGameApp _gameApp = null!;

    private TaskCompletionSource? _mainMenuReached;
    private bool _reloadRunning;

    private InputEngineComponent _inputEngine = null!;
    private readonly HashSet<InputId> _activeInputs = new();
    private bool _reloadComboWasActive;

    [Init]
    protected void Init()
    {
        _inputEngine = Scene.Engine.Get<InputEngineComponent>();
        _inputEngine.DeviceManager.OnBeforeProcessInput += OnBeforeProcessInput;
        Log.Default.WriteLine("[ModdingToolkit] Debug screen registered.");
    }

    [Destructor]
    protected void Destroy()
    {
        _inputEngine.DeviceManager.OnBeforeProcessInput -= OnBeforeProcessInput;
    }

    private void OnBeforeProcessInput(InputDeviceManager deviceManager)
    {
        var keyboard = deviceManager.Keyboard;
        if (keyboard is null)
            return;

        _activeInputs.Clear();
        keyboard.FillActive(_activeInputs);
        bool comboActive = _activeInputs.Contains(KeyboardInputs.Control)
                           && _activeInputs.Contains(KeyboardInputs.R);

        bool risingEdge = comboActive && !_reloadComboWasActive;
        _reloadComboWasActive = comboActive;

        if (risingEdge)
        {
            Log.Default.WriteLine("[ModdingToolkit] Ctrl+R pressed, triggering definition reload.");
            ReloadDefinitions();
        }
    }

    [Button]
    public void ReloadDefinitions()
    {
        ReloadDefinitionsAsync().SkipWait();
    }

    void ITransitionListener.OnTransitionToMainMenuEnd()
    {
        if (_mainMenuReached is {} tcs)
        {
            _mainMenuReached = null;
            // SetResult inline would resume the reload continuation inside the transition's
            // ForEach over scene entities; UnloadWorldData destroys entities and breaks that
            // iteration. Defer to the next queue pump instead.
            SynchronizationContext.Current!.Queue.Enqueue(() => tcs.SetResult());
        }
    }

    private async Task ReloadDefinitionsAsync()
    {
        if (_reloadRunning)
        {
            Log.Default.WriteLine("[ModdingToolkit] Reload already in progress, ignoring.");
            return;
        }

        _reloadRunning = true;
        try
        {
            var options = Scene.Single<IOptions>().GetOrCreatePart<GameOptions>();
            var latestGame = options.LatestGame;

            if (Scene.GameServer is not null || Scene.GameClient is not null)
            {
                var tcs = TaskCompletionSource.Create();
                _mainMenuReached = tcs;
                _gameApp.Disconnect();
                await tcs.Task;
            }

            await Scene.Single<GameDataLoaderComponent>().UnloadWorldData();
            Log.Default.WriteLine("[ModdingToolkit] World definition set unloaded.");

            if (latestGame is null)
            {
                Log.Default.WriteLine("[ModdingToolkit] No last played world to load, staying in main menu.");
                return;
            }

            if (await SaveHelper.TryGetSaveAsync(latestGame.Value) is not {} container)
            {
                Log.Default.WriteLine($"[ModdingToolkit] Last save '{latestGame.Value}' not found, staying in main menu.");
                return;
            }

            Log.Default.WriteLine($"[ModdingToolkit] Loading last world '{container.Id}'.");
            await _gameApp.LoadGameAsync(new WorldLoadArgs
            {
                EnableAutosave = options.AutoSave,
                SaveId = container.Id,
            });
        }
        finally
        {
            _reloadRunning = false;
        }
    }
}
