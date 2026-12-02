//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using RetroTerm.Desktop.Printing;

namespace RetroTerm.Desktop.Views;

/// <summary>
/// The small window shown after a print PDF is made, when the connection's print setting is Ask
/// (Ronny, 30 November 2026): Open (the default PDF viewer), Preview (the sheets as they will
/// print, then Print or Cancel; 1 December 2026), Print (the system printer) or Cancel (the PDF
/// stays where it is). For every terminal type and every kind of print.
/// </summary>
/// <remarks>
/// Never modal and never waited on: the session that made the PDF has already gone on, and the
/// window only acts on the file. Scripts and MCP never cause it (AfterPdfOutput).
/// </remarks>
public sealed class PrintedPdfWindow : Window
{
    private readonly string _path;
    private readonly IPrintedFileActions _actions;

    /// <summary>
    /// Builds the window for one PDF.
    /// </summary>
    /// <param name="path">
    /// The PDF just made.
    /// </param>
    /// <param name="actions">
    /// What Open and Print do.
    /// </param>
    public PrintedPdfWindow(string path, IPrintedFileActions actions)
    {
        _path = path ?? throw new ArgumentNullException(nameof(path));
        _actions = actions ?? throw new ArgumentNullException(nameof(actions));
        Title = "Printed";
        Width = 480;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        this[!BackgroundProperty] = new DynamicResourceExtension("WindowBackgroundBrush");

        var panel = new StackPanel { Spacing = 12, Margin = new Thickness(20) };
        var text = new TextBlock
        {
            Name = "PrintedText",
            Text = "The print is saved as " + Path.GetFileName(path) + " in " + Path.GetDirectoryName(path) + ".",
            TextWrapping = TextWrapping.Wrap,
        };
        text[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("PrimaryTextBrush");
        panel.Children.Add(text);

        var open = new Button { Content = "Open", Name = "OpenButton", Classes = { "Primary" }, IsDefault = true };
        open.Click += (_, _) => DoOpen();
        var preview = new Button { Content = "Preview...", Name = "PreviewButton", Classes = { "Secondary" } };
        preview.Click += (_, _) => DoPreview();
        var print = new Button { Content = "Print", Name = "PrintButton", Classes = { "Secondary" } };
        print.Click += (_, _) => DoPrint();
        var cancel = new Button { Content = "Cancel", Name = "CancelButton", Classes = { "Secondary" }, IsCancel = true };
        cancel.Click += (_, _) => Close();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        // The Windows order (UI style guide section 6): the main action first, Cancel last.
        buttons.Children.Add(open);
        buttons.Children.Add(preview);
        buttons.Children.Add(print);
        buttons.Children.Add(cancel);
        panel.Children.Add(buttons);
        Content = panel;

        // Built in code, so no XAML registers the names: done here, so FindControl finds the
        // buttons by name as it does in every XAML window.
        RegisterNames(this);
    }

    /// <summary>
    /// Gets the PDF this window is about.
    /// </summary>
    public string PdfPath => _path;

    /// <summary>
    /// Gets the print Print started, so a test can wait for it instead of sleeping.
    /// </summary>
    internal Task LastPrintForTesting { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Shows the window for a PDF on the UI thread, from any thread, without waiting for it.
    /// </summary>
    /// <param name="path">
    /// The PDF.
    /// </param>
    /// <param name="actions">
    /// What Open and Print do.
    /// </param>
    public static void ShowFor(string path, IPrintedFileActions actions)
    {
        global::Avalonia.Threading.Dispatcher.UIThread.Post(() => new PrintedPdfWindow(path, actions).Show());
    }

    private void DoOpen()
    {
        try
        {
            _actions.Open(_path);
        }
        catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception || ex is IOException)
        {
            // No PDF viewer registered: said in the window rather than lost.
            ((TextBlock)((StackPanel)Content!).Children[0]).Text = "Could not open " + Path.GetFileName(_path) + ": " + ex.Message;
            return;
        }

        Close();
    }

    /// <summary>
    /// Gets the preview window Preview opened, for the tests.
    /// </summary>
    internal PrintPreviewWindow? LastPreviewForTesting { get; private set; }

    // Preview: the sheets in a window of their own, which has its own Print; this one closes.
    private void DoPreview()
    {
        LastPreviewForTesting = PrintPreviewWindow.ShowForFile(_path, _actions, null);
        Close();
    }

    private void DoPrint()
    {
        LastPrintForTesting = _actions.PrintAsync(_path);
        Close();
    }

    // Registers every named control under the window in a name scope of its own.
    private static void RegisterNames(Window window)
    {
        var scope = new NameScope();
        NameScope.SetNameScope(window, scope);
        var pending = new System.Collections.Generic.List<ILogical> { (ILogical)window.Content! };
        for (int i = 0; i < pending.Count; i++)
        {
            if (pending[i] is StyledElement element && !string.IsNullOrEmpty(element.Name))
            {
                scope.Register(element.Name, element);
            }

            var children = pending[i].LogicalChildren;
            for (int c = 0; c < children.Count; c++)
            {
                pending.Add(children[c]);
            }
        }

        scope.Complete();
    }
}
