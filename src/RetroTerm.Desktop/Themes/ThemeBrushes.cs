//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace RetroTerm.Desktop.Themes;

/// <summary>
/// The one way code-built windows get a theme colour (UI style guide section 9). Never keep a
/// brush in a <c>static readonly</c> field: it captures the colour once and does not follow a
/// theme change. Use <see cref="Bind"/> for a control that lives on screen, so the colour follows
/// the theme; use <see cref="Get"/> only for something drawn fresh each time (a new log line).
/// </summary>
public static class ThemeBrushes
{
    /// <summary>
    /// Ties a colour property of a control to a theme resource, so it changes with the theme.
    /// </summary>
    /// <param name="control">The control to colour.</param>
    /// <param name="property">The colour property, such as <c>TextBlock.ForegroundProperty</c>.</param>
    /// <param name="key">The theme resource name, such as <c>PrimaryTextBrush</c>.</param>
    public static void Bind(Control control, AvaloniaProperty property, string key)
    {
        control.Bind(property, control.GetResourceObservable(key));
    }

    /// <summary>
    /// The current theme's brush for a resource name, read now. The caller must ask again after
    /// a theme change; a missing name throws, so a typing mistake fails loudly.
    /// </summary>
    /// <param name="key">The theme resource name, such as <c>WarningBrush</c>.</param>
    /// <returns>The brush the active theme holds under that name.</returns>
    public static IBrush Get(string key)
    {
        Application? app = Application.Current;
        if (app != null && app.TryFindResource(key, app.ActualThemeVariant, out object? value) && value is IBrush brush)
        {
            return brush;
        }

        throw new System.InvalidOperationException("The theme has no brush called " + key);
    }
}
