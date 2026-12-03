// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;

namespace osu.Game.Graphics.Cursor
{
    /// <summary>
    /// Analytic damped spring, independent of the display frame rate for a constant target.
    /// </summary>
    public class EffectSpring
    {
        public double Value { get; private set; }
        public double Velocity { get; private set; }

        public void Reset(double value = 0)
        {
            Value = double.IsFinite(value) ? value : 0;
            Velocity = 0;
        }

        public void Update(double target, double seconds, double frequency, double damping)
        {
            if (!double.IsFinite(target))
                target = 0;

            if (!double.IsFinite(seconds) || seconds < 0 || seconds > 0.25)
            {
                Reset(target);
                return;
            }

            double omega = 2 * Math.PI * Math.Clamp(frequency, 0.1, 30);
            double zeta = Math.Clamp(damping, 0.05, 0.99);
            double damped = omega * Math.Sqrt(1 - zeta * zeta);
            double offset = Value - target;
            double a = Velocity + zeta * omega * offset;
            double sin = Math.Sin(damped * seconds);
            double cos = Math.Cos(damped * seconds);
            double decay = Math.Exp(-zeta * omega * seconds);
            Value = target + decay * (offset * cos + a / damped * sin);
            Velocity = decay * (Velocity * cos - (zeta * omega * Velocity + omega * omega * offset) / damped * sin);
            if (!double.IsFinite(Value) || !double.IsFinite(Velocity))
                Reset(target);
        }
    }
}
