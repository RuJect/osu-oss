// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Graphics;
using osu.Framework.Utils;

namespace osu.Game.Graphics.Cursor
{
    /// <summary>
    /// Shared motion blur timing and weighting helpers.
    /// </summary>
    /// <remarks>
    /// The formulas match Danser's motion blur implementation. Weights are ordered from the oldest
    /// sample (index 0) to the newest sample (index <c>frames - 1</c>) and are normalised to sum to 1.
    /// </remarks>
    public static class MotionBlurWeights
    {
        /// <summary>
        /// Danser's default oversampling multiplier.
        /// </summary>
        public const int DANSER_OVERSAMPLE = 16;

        /// <summary>
        /// Danser's default number of blended frames.
        /// </summary>
        public const int DANSER_BLEND_FRAMES = 24;

        /// <summary>
        /// Danser's default Gaussian weight multiplier.
        /// </summary>
        public const float DANSER_GAUSS_MULTIPLIER = 1.5f;

        /// <summary>
        /// Danser's default reference FPS.
        /// </summary>
        public const double DANSER_REFERENCE_FPS = 60;

        /// <summary>
        /// Calculates the time between the oldest and newest sample.
        /// </summary>
        public static double CalculateWindow(int frames, double referenceFps, int oversample)
        {
            if (frames <= 1 || referenceFps <= 0 || oversample <= 0)
                return 0;

            return (frames - 1) / (referenceFps * oversample);
        }

        /// <summary>
        /// Returns the time offset of a sample relative to the current time.
        /// </summary>
        public static double GetSampleTimeOffset(int index, int frames, double referenceFps, int oversample)
        {
            if (frames <= 1 || referenceFps <= 0 || oversample <= 0)
                return 0;

            return -(frames - 1 - index) / (referenceFps * oversample);
        }

        /// <summary>
        /// Calculates normalised blend weights ordered from oldest to newest.
        /// </summary>
        public static float[] Calculate(int frames, MotionBlurBlendFunction function, float gaussMultiplier)
        {
            if (frames <= 0)
                return Array.Empty<float>();

            float[] weights = new float[frames];

            if (frames == 1)
            {
                weights[0] = 1;
                return weights;
            }

            double sum = 0;

            for (int i = 0; i < frames; i++)
            {
                double t = (double)i / (frames - 1);
                double weight = 1 + applyFunction(function, t, gaussMultiplier) * 100;

                weights[i] = (float)weight;
                sum += weight;
            }

            if (sum <= 0)
            {
                Array.Fill(weights, 1f / frames);
                return weights;
            }

            for (int i = 0; i < frames; i++)
                weights[i] = (float)(weights[i] / sum);

            return weights;
        }

        private static double applyFunction(MotionBlurBlendFunction function, double t, float gaussMultiplier)
        {
            switch (function)
            {
                case MotionBlurBlendFunction.Flat:
                    return 1;

                case MotionBlurBlendFunction.Linear:
                    return t;

                case MotionBlurBlendFunction.Gauss:
                    return Math.Exp(-Math.Pow(gaussMultiplier * (t - 1), 2));

                case MotionBlurBlendFunction.GaussSymmetric:
                    return Math.Exp(-Math.Pow(gaussMultiplier * (t * 2 - 1), 2));

                case MotionBlurBlendFunction.PyramidSymmetric:
                    return 1 - Math.Abs(t * 2 - 1);

                case MotionBlurBlendFunction.SemiCircle:
                    return Math.Sqrt(1 - Math.Pow(0.5 - t, 2));

                case MotionBlurBlendFunction.InBack:
                    return Interpolation.ApplyEasing(Easing.InBack, t) + 0.100004;

                case MotionBlurBlendFunction.InOutBack:
                    return Interpolation.ApplyEasing(Easing.InOutBack, t) + 0.100004;

                default:
                    return Interpolation.ApplyEasing(toEasing(function), t);
            }
        }

        private static Easing toEasing(MotionBlurBlendFunction function)
        {
            switch (function)
            {
                case MotionBlurBlendFunction.InQuad: return Easing.InQuad;
                case MotionBlurBlendFunction.OutQuad: return Easing.OutQuad;
                case MotionBlurBlendFunction.InOutQuad: return Easing.InOutQuad;
                case MotionBlurBlendFunction.InCubic: return Easing.InCubic;
                case MotionBlurBlendFunction.OutCubic: return Easing.OutCubic;
                case MotionBlurBlendFunction.InOutCubic: return Easing.InOutCubic;
                case MotionBlurBlendFunction.InQuart: return Easing.InQuart;
                case MotionBlurBlendFunction.OutQuart: return Easing.OutQuart;
                case MotionBlurBlendFunction.InOutQuart: return Easing.InOutQuart;
                case MotionBlurBlendFunction.InQuint: return Easing.InQuint;
                case MotionBlurBlendFunction.OutQuint: return Easing.OutQuint;
                case MotionBlurBlendFunction.InOutQuint: return Easing.InOutQuint;
                case MotionBlurBlendFunction.InSine: return Easing.InSine;
                case MotionBlurBlendFunction.OutSine: return Easing.OutSine;
                case MotionBlurBlendFunction.InOutSine: return Easing.InOutSine;
                case MotionBlurBlendFunction.InExpo: return Easing.InExpo;
                case MotionBlurBlendFunction.OutExpo: return Easing.OutExpo;
                case MotionBlurBlendFunction.InOutExpo: return Easing.InOutExpo;
                case MotionBlurBlendFunction.InCirc: return Easing.InCirc;
                case MotionBlurBlendFunction.OutCirc: return Easing.OutCirc;
                case MotionBlurBlendFunction.InOutCirc: return Easing.InOutCirc;
                case MotionBlurBlendFunction.OutBack: return Easing.OutBack;
                default: return Easing.None;
            }
        }
    }
}
