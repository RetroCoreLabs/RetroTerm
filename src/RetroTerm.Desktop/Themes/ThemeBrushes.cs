//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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

    // The colour properties a code-built control sets from Get(): looked at by Recolour.
    private static readonly AvaloniaProperty[] ColourProperties =
    {
        TemplatedControl.BackgroundProperty,
        TemplatedControl.ForegroundProperty,
        TemplatedControl.BorderBrushProperty,
        TextBlock.ForegroundProperty,
        TextBlock.BackgroundProperty,
        Border.BackgroundProperty,
        Border.BorderBrushProperty,
        Panel.BackgroundProperty,
        Avalonia.Controls.Shapes.Shape.FillProperty,
        Avalonia.Controls.Shapes.Shape.StrokeProperty,
    };

    /// <summary>
    /// Re-colours a window built with <see cref="Get"/> after a theme change. Each brush
    /// <see cref="Get"/> hands out is the theme dictionary's own object, so a control still
    /// holding one of the old theme's brushes is given the new theme's brush of the same name.
    /// Brushes that did not come from the old theme (a colour scheme preview, a hardware colour)
    /// are left alone.
    /// </summary>
    /// <param name="root">
    /// The window or control to walk, with everything under it.
    /// </param>
    /// <param name="oldColours">
    /// The old theme's colours, <see cref="ThemeManager.PreviousColours"/>.
    /// </param>
    /// <param name="newColours">
    /// The new theme's colours, <see cref="ThemeManager.CurrentColours"/>.
    /// </param>
    public static void Recolour(StyledElement root, ResourceDictionary? oldColours, ResourceDictionary? newColours)
    {
        if (oldColours == null || newColours == null)
            return;

        // Old brush object -> its name, once, so each control costs a dictionary lookup.
        var names = new System.Collections.Generic.Dictionary<IBrush, object>(ReferenceComparer.Instance);
        object[] keys = new object[oldColours.Count];
        oldColours.Keys.CopyTo(keys, 0);
        for (int i = 0; i < keys.Length; i++)
        {
            if (oldColours.TryGetValue(keys[i], out object? value) && value is IBrush b)
                names[b] = keys[i];
        }

        RecolourTree(root, names, newColours);
    }

    private static void RecolourTree(StyledElement node, System.Collections.Generic.Dictionary<IBrush, object> names, ResourceDictionary newColours)
    {
        for (int i = 0; i < ColourProperties.Length; i++)
        {
            AvaloniaProperty p = ColourProperties[i];
            if (!AvaloniaPropertyRegistry.Instance.IsRegistered(node, p) || !node.IsSet(p))
                continue;
            if (node.GetValue(p) is IBrush old && names.TryGetValue(old, out object? key)
                && newColours.TryGetValue(key, out object? fresh) && fresh is IBrush)
            {
                node.SetValue(p, fresh);
            }
        }

        Avalonia.LogicalTree.ILogical logical = node;
        Avalonia.Collections.IAvaloniaReadOnlyList<Avalonia.LogicalTree.ILogical> children = logical.LogicalChildren;
        for (int i = 0; i < children.Count; i++)
        {
            if (children[i] is StyledElement child)
                RecolourTree(child, names, newColours);
        }
    }

    // Compares brushes by object, not by colour: two themes can share a colour under two names.
    private sealed class ReferenceComparer : System.Collections.Generic.IEqualityComparer<IBrush>
    {
        public static readonly ReferenceComparer Instance = new ReferenceComparer();

        public bool Equals(IBrush? x, IBrush? y) => ReferenceEquals(x, y);

        public int GetHashCode(IBrush obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
    }
}
