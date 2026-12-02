// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

namespace osu.Game.Graphics.Cursor
{
    /// <summary>
    /// The weight curve used when blending motion blur samples.
    /// Mirrors the blending functions available in Danser.
    /// </summary>
    public enum MotionBlurBlendFunction
    {
        Flat,
        Linear,
        InQuad,
        OutQuad,
        InOutQuad,
        InCubic,
        OutCubic,
        InOutCubic,
        InQuart,
        OutQuart,
        InOutQuart,
        InQuint,
        OutQuint,
        InOutQuint,
        InSine,
        OutSine,
        InOutSine,
        InExpo,
        OutExpo,
        InOutExpo,
        InCirc,
        OutCirc,
        InOutCirc,
        InBack,
        OutBack,
        InOutBack,
        Gauss,
        GaussSymmetric,
        PyramidSymmetric,
        SemiCircle,
    }
}
