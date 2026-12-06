// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics.Sprites;
using osu.Game.Configuration;
using osu.Game.Graphics.Fonts;

namespace osu.Game.Graphics.Sprites
{
    public partial class OsuSpriteText : SpriteText
    {
        [Obsolete("Use TruncatingSpriteText instead.")]
        public new bool Truncate
        {
            set => throw new InvalidOperationException($"Use {nameof(TruncatingSpriteText)} instead.");
        }

        public OsuSpriteText()
        {
            Shadow = true;
            Font = OsuFont.Default;
        }

        private SpecialConfigManager? specialConfig;
        private SpecialFontManager? specialFonts;
        private IBindable<bool>? separateRoles;
        private readonly List<IBindable<string>> fontBindings = new List<IBindable<string>>();

        private string? originalFamily;
        private bool ignoreSpecialFonts;

        [BackgroundDependencyLoader(true)]
        private void load(SpecialConfigManager? config, SpecialFontManager? fonts)
        {
            specialConfig = config;
            specialFonts = fonts;
            originalFamily = Font.Family;

            if (config == null)
                return;

            separateRoles = config.GetBindable<bool>(SpecialSetting.FontUseSeparateRoles);
            separateRoles.BindValueChanged(_ => onFontChanged());

            foreach (SpecialSetting setting in new[]
                     {
                         SpecialSetting.FontCommon,
                         SpecialSetting.FontMain,
                         SpecialSetting.FontAlternate,
                         SpecialSetting.FontNumeric,
                         SpecialSetting.FontInter,
                     })
            {
                IBindable<string> binding = config.GetBindable<string>(setting);
                fontBindings.Add(binding);
                binding.BindValueChanged(_ => onFontChanged());
            }

            onFontChanged();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (specialFonts != null)
                specialFonts.FontsChanged += onFontChanged;

            onFontChanged();
        }

        /// <summary>
        /// Overrides the base family of this text, optionally opting out of the global interface font configuration.
        /// </summary>
        internal void SetBaseFont(FontUsage font, bool ignoreSpecialFonts = false)
        {
            this.ignoreSpecialFonts = ignoreSpecialFonts;
            originalFamily = font.Family;
            Font = font;

            if (!ignoreSpecialFonts)
                onFontChanged();
        }

        private void onFontChanged()
        {
            if (specialConfig == null || ignoreSpecialFonts)
                return;

            string? family = SpecialFontConfiguration.Resolve(specialConfig, specialFonts, originalFamily);

            if (!string.IsNullOrEmpty(family))
                Font = Font.With(family: family);
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing)
            {
                if (specialFonts != null)
                    specialFonts.FontsChanged -= onFontChanged;

                separateRoles?.UnbindAll();

                foreach (IBindable<string> binding in fontBindings)
                    binding.UnbindAll();
            }

            base.Dispose(isDisposing);
        }
    }
}
