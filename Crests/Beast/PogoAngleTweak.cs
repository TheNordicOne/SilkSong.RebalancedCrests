using BepInEx.Configuration;
using HutongGames.PlayMaker.Actions;
using RebalancedCrests.Core;
using RebalancedCrests.Menu;
using UnityEngine;

namespace RebalancedCrests.Crests.Beast
{
    /// <summary>
    /// Points Beast's Down-slash (the spin pogo) more towards the ground. The Crest Attacks FSM state
    /// "Spinball Launch Start" launches the spin with SetVelocityByScale speed -25 (forward), ySpeed 0. Gravity and
    /// the -90 force of "SpinBall Air" then bend it down. The tweak keeps the launch speed of 25 and aims it the set
    /// angle below horizontal. Hunter's pogo goes at 45 degrees (same forward and down speed). Only Beast uses the state.
    /// </summary>
    internal sealed class PogoAngleTweak : Tweak
    {
        private const string LaunchState = "Spinball Launch Start";
        private const float LaunchSpeed = 25f;

        private readonly ConfigEntry<float> _angle;

        internal PogoAngleTweak(ConfigFile config)
            : base(config, Crest.Beast, "Down-slash - Steeper angle",
                "The Down-slash launches at an angle towards the ground instead of straight forward. "
                + "Vanilla: it launches forward and curves down.")
        {
            _angle = config.Bind(Crest.Name, "Down-slash - Angle", 45f,
                new ConfigDescription(
                    "Launch angle below horizontal in degrees, at the same speed. 45 = like Hunter's pogo. 0 = vanilla.",
                    new AcceptableValueRange<float>(0f, 90f)))
                .OnlyWith(Enabled);
        }

        internal override void Apply(HeroController hero)
        {
            var launch = hero.GetFsm("Crest Attacks").GetState(LaunchState).GetAction<SetVelocityByScale>();
            var angle = (IsEnabled ? _angle.Value : 0f) * Mathf.Deg2Rad;
            launch.speed.Value = -LaunchSpeed * Mathf.Cos(angle);
            launch.ySpeed.Value = -LaunchSpeed * Mathf.Sin(angle);
            Core.DebugLog.Tweak(this, $"Down-slash launch set to x={launch.speed.Value:0.##} y={launch.ySpeed.Value:0.##}");
        }
    }
}
