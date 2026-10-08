namespace MyMod;

public sealed partial class Plugin : IBarotraumaPlugin
{
    public static readonly IDebugConsole DebugConsoleService = PluginServiceProvider.GetService<IDebugConsole>();
    public static readonly ISimpleHookService HookService = PluginServiceProvider.GetService<ISimpleHookService>();
    public static readonly IHarmonyProvider HarmonyProvider = PluginServiceProvider.GetService<IHarmonyProvider>();
    public static readonly ISettingsService SettingsService = PluginServiceProvider.GetService<ISettingsService>();
    public static readonly IContentFileRegistrar ContentFileRegistrar = PluginServiceProvider.GetService<IContentFileRegistrar>();
    public static readonly IContentPackageRetrievalService ContentPackageRetrievalService = PluginServiceProvider.GetService<IContentPackageRetrievalService>();
    public static readonly IGameScreen GameScreenService = PluginServiceProvider.GetService<IGameScreen>();
    public static readonly IGameNetwork NetworkService = PluginServiceProvider.GetService<IGameNetwork>();
    public static readonly IEventActionRegistrar EventActionRegistrar = PluginServiceProvider.GetService<IEventActionRegistrar>();
    public static readonly IItemComponentRegistrar ItemComponentRegistrar = PluginServiceProvider.GetService<IItemComponentRegistrar>();
    public static readonly IStatusEffectService StatusEffectService = PluginServiceProvider.GetService<IStatusEffectService>();

    public void Init()
    {
        InitProjSpecific();
    }

    public void OnContentLoaded()
    {
        OnContentLoadedProjSpecific();
    }

    public void Dispose()
    {
        DisposeProjSpecific();
    }

    internal partial void InitProjSpecific();

    internal partial void OnContentLoadedProjSpecific();

    internal partial void DisposeProjSpecific();
}
