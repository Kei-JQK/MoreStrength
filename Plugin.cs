using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MoreStrength
{
    /// <summary>
    /// More Strength - carry heavier things and push vehicles harder, for The Long Drive
    /// (beta build 2024.11.26b) running under TLD RevaMP / BepInEx 5.
    ///
    /// It only writes a handful of public fields on the player controller, which the game
    /// reads every frame, so it needs no Harmony patches and cannot break a game method:
    ///
    ///   fpscontroller.maxWeight       mass (kg) at which a held item becomes "too heavy":
    ///                                 the game fades the hold force to zero at this mass,
    ///                                 which is why a full 60 L barrel cannot be carried.
    ///   fpscontroller.maxPickupForce  the speed cap (m/s) of the held body, times weightM.
    ///   fpscontroller.dropDist        how far the item may lag behind the hold point before
    ///                                 the game drops it.
    ///   mainscript.pushForce          global push force for pushablescript.Push (cars, carts).
    ///   fpscontroller.pushgripForce   force of the push-grip (grab and walk a vehicle).
    /// </summary>
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "keijqk.morestrength";
        public const string Name = "More Strength";
        public const string Version = "0.1.0";

        internal static Plugin Instance;

        /// <summary>
        /// A log source of our own: the game destroys BepInEx's manager object (and with it this
        /// plugin's Unity object) when a scene loads, so Instance-based logging goes silent after
        /// the first scene. This one keeps writing for the whole session.
        /// </summary>
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(Name);

        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<float> CarryMaxKg;
        internal static ConfigEntry<float> HoldSpeed;
        internal static ConfigEntry<float> DropDistance;
        internal static ConfigEntry<float> PushMultiplier;
        internal static ConfigEntry<float> PushGripMultiplier;

        private void Awake()
        {
            Instance = this;

            Enabled = Config.Bind<bool>(
                "General", "Enabled", true,
                "Turn the whole mod off without uninstalling it.");

            // No AcceptableValueRange on purpose, and that is the whole trick here: RevaMP's
            // settings card draws a +/- stepper only for a *ranged* number, and a typed text field
            // (the same control Trailer Hitches uses for "0,-0.0945,-2.26") for a plain one. With no
            // range the card shows an input box and commits what you type on Enter; a value it
            // cannot parse is refused and the box goes back to the old number. The limits that the
            // range used to enforce are applied in StrengthTicker instead.
            CarryMaxKg = Config.Bind<float>(
                "Strength", "CarryMaxKg", 500f,
                "Heaviest item mass (kg) the player can still carry and lift. Vanilla is 85, which is " +
                "why a full 60 L water barrel stops moving. 500 covers barrels, engines and wheels " +
                "comfortably; 1500-2500 shifts whole cars. Type a number (1-100000).");

            HoldSpeed = Config.Bind<float>(
                "Strength", "HoldSpeed", 12f,
                "Speed cap (m/s) of the item in your hands. Vanilla is 6, so heavy items crawl behind " +
                "the hold point and then get dropped. Type a number (0.1-1000).");

            DropDistance = Config.Bind<float>(
                "Strength", "DropDistance", 4f,
                "How far (m) an item may lag behind the hold point before the game drops it. Vanilla is " +
                "1.25. Type a number (0.1-1000).");

            PushMultiplier = Config.Bind<float>(
                "Strength", "PushMultiplier", 3f,
                "Multiplier on the force used when pushing a vehicle with the push key (vanilla = 1). " +
                "Type a number (1-1000).");

            PushGripMultiplier = Config.Bind<float>(
                "Strength", "PushGripMultiplier", 3f,
                "Multiplier on the push-grip force (grabbing a vehicle and walking/dragging it; " +
                "vanilla = 1). Type a number (1-1000).");

            StrengthTicker.Install();
            Log.LogInfo(Name + " " + Version + " loaded: carry " + CarryMaxKg.Value + " kg, push x" + PushMultiplier.Value);
        }
    }

    /// <summary>
    /// Applies the configured numbers to the local player every frame.
    ///
    /// Why the runner is built like this: the game destroys BepInEx's manager object - and any
    /// plain DontDestroyOnLoad object - when a scene loads, so a component made in Awake stops
    /// ticking the moment the menu or a world loads. RevaMP's own runner uses
    /// HideFlags.HideAndDontSave for that reason, and this one also re-creates itself from a
    /// static sceneLoaded handler (which survives object destruction) in case the game wipes it
    /// anyway.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    public class StrengthTicker : MonoBehaviour
    {
        private static StrengthTicker _instance;
        private static bool _hooked;

        internal static void Install()
        {
            if (!_hooked)
            {
                _hooked = true;
                SceneManager.sceneLoaded += OnSceneLoaded;
            }
            Ensure();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Ensure();
        }

        private static void Ensure()
        {
            if (_instance != null) return;
            var host = new GameObject("MoreStrength");
            host.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<StrengthTicker>();
        }

        private fpscontroller _player;
        private float _origMaxWeight = 85f;
        private float _origHoldSpeed = 6f;
        private float _origDropDistance = 1.25f;
        private float _origPushForce = 500f;
        private float _origPushGripForce = 300f;
        private bool _captured;
        private bool _loggedApply;

        private void Awake()
        {
            _instance = this;
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(_instance, this)) _instance = null;
        }

        private void Update()
        {
            if (!Plugin.Enabled.Value)
            {
                Restore();
                return;
            }

            var game = mainscript.s;
            if (game == null) return;
            var player = game.player;
            if (player == null) return;

            if (!_captured || !ReferenceEquals(player, _player))
            {
                _player = player;
                _origMaxWeight = player.maxWeight;
                _origHoldSpeed = player.maxPickupForce;
                _origDropDistance = player.dropDist;
                _origPushForce = game.pushForce;
                _origPushGripForce = player.pushgripForce;
                _captured = true;
                _loggedApply = false;
            }

            // Carry: never below the game's own value, so a small number in the config is harmless.
            float kg = Num(Plugin.CarryMaxKg.Value, 500f, 1f, 100000f);
            if (kg < _origMaxWeight) kg = _origMaxWeight;
            player.maxWeight = kg;

            float hold = Num(Plugin.HoldSpeed.Value, 6f, 0.1f, 1000f);
            if (hold < _origHoldSpeed) hold = _origHoldSpeed;
            player.maxPickupForce = hold;

            float drop = Num(Plugin.DropDistance.Value, 1.25f, 0.1f, 1000f);
            if (drop < _origDropDistance) drop = _origDropDistance;
            player.dropDist = drop;

            float push = Num(Plugin.PushMultiplier.Value, 1f, 1f, 1000f);
            game.pushForce = _origPushForce * push;

            float grip = Num(Plugin.PushGripMultiplier.Value, 1f, 1f, 1000f);
            player.pushgripForce = _origPushGripForce * grip;

            if (!_loggedApply)
            {
                _loggedApply = true;
                Plugin.Log.LogInfo(
                    "applied to player: maxWeight " + _origMaxWeight + " -> " + player.maxWeight +
                    ", hold " + _origHoldSpeed + " -> " + player.maxPickupForce +
                    ", dropDist " + _origDropDistance + " -> " + player.dropDist +
                    ", pushForce " + _origPushForce + " -> " + game.pushForce +
                    ", pushgrip " + _origPushGripForce + " -> " + player.pushgripForce);
            }
        }

        /// <summary>A typed number, kept sane: nonsense falls back, then clamps.</summary>
        private static float Num(float value, float fallback, float min, float max)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) value = fallback;
            if (value < min) value = min;
            if (value > max) value = max;
            return value;
        }

        /// <summary>Puts the game's own numbers back (config Enabled = false, no restart needed).</summary>
        private void Restore()
        {
            if (!_captured || _player == null) return;
            _player.maxWeight = _origMaxWeight;
            _player.maxPickupForce = _origHoldSpeed;
            _player.dropDist = _origDropDistance;
            var game = mainscript.s;
            if (game != null) game.pushForce = _origPushForce;
            _player.pushgripForce = _origPushGripForce;
            _captured = false;
            _player = null;
        }
    }
}

