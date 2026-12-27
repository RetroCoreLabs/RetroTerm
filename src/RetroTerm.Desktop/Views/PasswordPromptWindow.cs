//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Threading;
using RetroTerm.Core.Scripting;

namespace RetroTerm.Desktop.Views;

/// <summary>
/// The question a script asks when it needs a password it does not keep (SENDSECRET ask=): one
/// line of question, a box that shows dots for what is typed, OK and Cancel. Coloured by the
/// theme like the quick-connect window's password box.
/// </summary>
public sealed class PasswordPromptWindow : Window
{
    private readonly TextBox _box;
    private bool _answered;

    /// <summary>
    /// Initializes a new instance of the <see cref="PasswordPromptWindow"/> class.
    /// </summary>
    /// <param name="question">
    /// The script's question.
    /// </param>
    public PasswordPromptWindow(string question)
    {
        Title = "A script needs a password";
        Width = 420;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        this[!BackgroundProperty] = new DynamicResourceExtension("ControlBackgroundBrush");

        var text = new TextBlock { Text = question, TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 13 };
        text[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("PrimaryTextBrush");
        var note = new TextBlock
        {
            Text = "It is typed into the screen and not kept anywhere.",
            FontSize = 12,
        };
        note[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("SecondaryTextBrush");

        _box = new TextBox { Name = "SecretBox", PasswordChar = '\u2022', Padding = new Thickness(8, 6), FontSize = 13, BorderThickness = new Thickness(1) };
        _box[!TextBox.BackgroundProperty] = new DynamicResourceExtension("SectionBackgroundBrush");

        var cancel = new Button { Name = "CancelBtn", Content = "Cancel", Padding = new Thickness(11, 5, 11, 6) };
        cancel.Classes.Add("Secondary");
        cancel.Click += (_, _) => Close();
        var ok = new Button { Name = "OkBtn", Content = "OK", Padding = new Thickness(11, 5, 11, 6) };
        ok.Classes.Add("Primary");
        ok.Click += (_, _) => Answer();
        _box.KeyDown += OnBoxKeyDown;

        Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 10,
            Children =
            {
                text,
                note,
                _box,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 8,
                    Children = { cancel, ok },
                },
            },
        };
        Opened += (_, _) => _box.Focus();
    }

    /// <summary>
    /// Gets the password typed, or null when the window was cancelled or is still open.
    /// </summary>
    public string? Secret => _answered ? _box.Text ?? string.Empty : null;

    /// <summary>
    /// Gets the box the password is typed into, for a test.
    /// </summary>
    internal TextBox SecretBoxForTesting => _box;

    /// <summary>
    /// Types into the box and presses OK, for a test.
    /// </summary>
    /// <param name="secret">
    /// The password.
    /// </param>
    internal void AnswerForTesting(string secret)
    {
        _box.Text = secret;
        Answer();
    }

    private void OnBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Answer();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    private void Answer()
    {
        _answered = true;
        Close();
    }
}

/// <summary>
/// Answers SENDSECRET ask= with <see cref="PasswordPromptWindow"/>, over the main window, on the UI
/// thread whatever thread the script runs on.
/// </summary>
public sealed class WindowSecretPrompt : ISecretPrompt
{
    /// <inheritdoc/>
    public Task<string?> AskAsync(string question, CancellationToken cancellationToken)
    {
        return Dispatcher.UIThread.InvokeAsync(async () =>
        {
            var window = new PasswordPromptWindow(question);
            Window? owner = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
            using (cancellationToken.Register(() => Dispatcher.UIThread.Post(window.Close)))
            {
                if (owner != null)
                {
                    await window.ShowDialog(owner);
                }
                else
                {
                    var closed = new TaskCompletionSource<bool>();
                    window.Closed += (_, _) => closed.TrySetResult(true);
                    window.Show();
                    await closed.Task;
                }
            }

            return window.Secret;
        });
    }
}
