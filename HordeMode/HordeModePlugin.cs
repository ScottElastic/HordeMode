using BepInEx;
using Jotunn.Managers;
using Jotunn.Utils;

namespace HordeMode
{
    [BepInPlugin(PluginGUID, PluginName, PluginVersion)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
    internal class HordeModePlugin : BaseUnityPlugin
    {
        public const string PluginGUID = "com.hordemode.valheim";
        public const string PluginName = "HordeMode";
        public const string PluginVersion = "0.1.0";

        private void Awake()
        {
            HordeConfig.Bind(Config);
            CommandManager.Instance.AddConsoleCommand(new HordeCommand());

            gameObject.AddComponent<HordeDirector>();
            gameObject.AddComponent<HordeHud>();

            Jotunn.Logger.LogInfo($"{PluginName} {PluginVersion} loaded. Open the console (F5) and type: horde start");
        }
    }
}
