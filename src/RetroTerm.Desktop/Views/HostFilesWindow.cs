//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Session;
using RetroTerm.Core.Transfer;

namespace RetroTerm.Desktop.Views;

/// <summary>
/// IBM Host Files: one window on a 3270 tab to view, download or upload a host data set by its
/// name, the file moving through the terminal with IND$FILE.
/// </summary>
/// <remarks>
/// <para>
/// The window only collects the fields, picks the PC file and shows the outcome. Everything
/// else - the READY check, the host command, the transfer itself, the Clear afterwards - is
/// HostFileTransfer in RetroTerm.Core, the same code HOSTSEND and HOSTRECEIVE run (no business
/// logic in the UI layer, CLAUDE.md).
/// </para>
/// <para>
/// One transfer at a time: the three action buttons are disabled while one runs, and Cancel
/// stops the wait through the cancellation token RunAsync already takes. A transfer the host has
/// opened still ends with the host's message (IND-FILE-TRANSFER.md section 3.13).
/// </para>
/// </remarks>
public sealed class HostFilesWindow : Window
{
    private readonly TerminalSession _session;
    private readonly TextBox _dataSet;
    private readonly TextBlock _dataSetLabel;
    private readonly ComboBox _host;
    private readonly ComboBox _mode;
    private readonly TextBox _recfm;
    private readonly TextBox _lrecl;
    private readonly TextBox _blksize;
    private readonly TextBlock _recordLabel;
    private readonly Grid _record;
    private readonly TextBlock _blksizeLabel;
    private readonly Button _view;
    private readonly Button _download;
    private readonly Button _upload;
    private readonly Button _cancel;
    private readonly TextBlock _status;
    private CancellationTokenSource? _running;

    /// <summary>
    /// Builds the window for one 3270 tab.
    /// </summary>
    /// <param name="session">
    /// The tab's session; every transfer goes through its terminal.
    /// </param>
    /// <param name="tabName">
    /// The tab's name, for the title.
    /// </param>
    public HostFilesWindow(TerminalSession session, string tabName)
    {
        _session = session;
        Title = "IBM Host Files - " + tabName;
        Width = 560;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        this[!BackgroundProperty] = new DynamicResourceExtension("WindowBackgroundBrush");

        var panel = new StackPanel { Spacing = 8, Margin = new Thickness(20) };

        // The host type (Ronny, 30 November 2026), starting at the connection's. It decides how
        // the command is written, which screen counts as ready, and which fields show
        // (ShowFieldsFor).
        panel.Children.Add(Label("Host type"));
        _host = new ComboBox { Name = "HostTypeBox", HorizontalAlignment = HorizontalAlignment.Stretch };
        for (int i = 0; i < HostFileTransferHosts.DisplayNames.Count; i++)
        {
            _host.Items.Add(HostFileTransferHosts.DisplayNames[i]);
        }

        panel.Children.Add(_host);

        _dataSetLabel = Label(DataSetLabel(HostFileTransferHost.Tso));
        panel.Children.Add(_dataSetLabel);
        _dataSet = new TextBox { Name = "DataSetBox" };
        panel.Children.Add(_dataSet);

        panel.Children.Add(Label("Mode"));
        _mode = new ComboBox { Name = "ModeBox", HorizontalAlignment = HorizontalAlignment.Stretch };
        _mode.Items.Add("Text (translated, records end at CR LF)");
        _mode.Items.Add("Binary (bytes unchanged)");
        _mode.SelectedIndex = 0;
        panel.Children.Add(_mode);

        _recordLabel = Label("For Upload of a new data set only; empty means the host decides. A member takes none of them.");
        panel.Children.Add(_recordLabel);
        _record = new Grid { Name = "RecordFields", ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,*,Auto,*") };
        _recfm = new TextBox { Name = "RecfmBox", PlaceholderText = "F, V or U" };
        _lrecl = new TextBox { Name = "LreclBox", PlaceholderText = "80" };
        _blksize = new TextBox { Name = "BlksizeBox", PlaceholderText = "3120" };
        AddField(_record, 0, "RECFM", _recfm);
        AddField(_record, 2, "LRECL", _lrecl);
        _blksizeLabel = AddField(_record, 4, "BLKSIZE", _blksize);
        panel.Children.Add(_record);

        _status = new TextBlock { Name = "StatusText", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
        _status[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("PrimaryTextBrush");
        panel.Children.Add(_status);

        _view = new Button { Content = "View", Name = "ViewButton", Classes = { "Primary" } };
        _view.Click += async (_, _) => await OnViewClickAsync().ConfigureAwait(true);
        _download = new Button { Content = "Download...", Name = "DownloadButton", Classes = { "Secondary" } };
        _download.Click += async (_, _) => await OnDownloadClickAsync().ConfigureAwait(true);
        _upload = new Button { Content = "Upload...", Name = "UploadButton", Classes = { "Secondary" } };
        _upload.Click += async (_, _) => await OnUploadClickAsync().ConfigureAwait(true);
        _cancel = new Button { Content = "Cancel", Name = "CancelButton", Classes = { "Secondary" }, IsEnabled = false };
        _cancel.Click += (_, _) => _running?.Cancel();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        buttons.Children.Add(_cancel);
        buttons.Children.Add(_upload);
        buttons.Children.Add(_download);
        buttons.Children.Add(_view);
        panel.Children.Add(buttons);

        Content = panel;

        _host.SelectionChanged += (_, _) => ShowFieldsFor(SelectedHost);
        _host.SelectedIndex = (int)HostFileTransfer.HostOf(session);
        ShowFieldsFor(SelectedHost);

        // Closing the window stops the wait; a transfer the host has started still ends with
        // the host's message and closes its file then (HostFileTransfer.RunAsync).
        Closed += (_, _) => _running?.Cancel();

        ConfirmReplaceAsync = question => ConfirmReplaceDialog.AskAsync(this, question);
        ChooseForExistingFileAsync = question => ConfirmReplaceDialog.AskExistingAsync(this, question);
    }

    /// <summary>
    /// The status line's text while a transfer runs.
    /// </summary>
    /// <param name="bytes">
    /// The file bytes moved so far.
    /// </param>
    /// <returns>
    /// For example "Working ... 16367 bytes moved".
    /// </returns>
    public static string ProgressText(long bytes)
    {
        return "Working ... " + bytes.ToString(System.Globalization.CultureInfo.InvariantCulture) + " bytes moved";
    }

    /// <summary>
    /// Gets the host type chosen.
    /// </summary>
    public HostFileTransferHost SelectedHost => _host.SelectedIndex < 0 ? HostFileTransferHost.Tso : (HostFileTransferHost)_host.SelectedIndex;

    /// <summary>
    /// Chooses a host type, for a test or a caller that knows it.
    /// </summary>
    /// <param name="host">
    /// The host type.
    /// </param>
    public void ChooseHost(HostFileTransferHost host)
    {
        _host.SelectedIndex = (int)host;
    }

    /// <summary>
    /// Gets whether the RECFM, LRECL and BLKSIZE fields show (all three on TSO; RECFM and LRECL
    /// on VM/CMS; none on CICS).
    /// </summary>
    public (bool Recfm, bool Lrecl, bool Blksize) RecordFieldsShown => (_record.IsVisible && _recfm.IsVisible, _record.IsVisible && _lrecl.IsVisible, _record.IsVisible && _blksize.IsVisible);

    /// <summary>
    /// The label above the host file name for a host type.
    /// </summary>
    /// <param name="host">
    /// The host type.
    /// </param>
    /// <returns>
    /// The label.
    /// </returns>
    public static string DataSetLabel(HostFileTransferHost host)
    {
        return host == HostFileTransferHost.Cms
            ? "CMS file id: file name, file type and file mode, for example PROFILE EXEC A (the mode may be left out for A1)"
            : host == HostFileTransferHost.Cics
                ? "CICS file name, up to 8 characters, starting with a letter"
                : "Host data set, for example HERC01.DEMO.CNTL(HELLO) or 'SYS2.JCLLIB(X)' (without quotes TSO puts your user id in front)";
    }

    /// <summary>
    /// What the status line says before anything has run, for a host type.
    /// </summary>
    /// <param name="host">
    /// The host type.
    /// </param>
    /// <returns>
    /// The sentence.
    /// </returns>
    public static string ReadyHint(HostFileTransferHost host)
    {
        return host == HostFileTransferHost.Cms
            ? "CMS must show its ready message R; as the last thing on the screen."
            : host == HostFileTransferHost.Cics
                ? "CICS must show a cleared screen (press Clear first)."
                : "TSO must be at the READY prompt.";
    }

    // Shows only what the host type takes (Ronny, 30 November 2026; the "capability flags"
    // plan item was dropped for this): View, Download and Upload are SEND and RECEIVE, which
    // FTTERM gives for all three hosts (p.4-42, p.4-44, p.4-46), so they always show. The record
    // fields do not: RECFM and LRECL are "for SEND on VM/CMS and MVS/TSO only" (FTTERM p.4-56,
    // p.4-59) and BLKSIZE "for SEND on MVS/TSO only" (p.4-53). A field that is hidden is also
    // emptied, so nothing typed for one host goes to another.
    private void ShowFieldsFor(HostFileTransferHost host)
    {
        bool record = host != HostFileTransferHost.Cics;
        bool blksize = host == HostFileTransferHost.Tso;
        _record.IsVisible = record;
        _recordLabel.IsVisible = record;
        _recordLabel.Text = host == HostFileTransferHost.Cms
            ? "For Upload of a new file only; empty means the host decides. RECFM F or V, LRECL 1 to 256."
            : "For Upload of a new data set only; empty means the host decides. A member takes none of them.";
        _recfm.PlaceholderText = host == HostFileTransferHost.Cms ? "F or V" : "F, V or U";
        _blksize.IsVisible = blksize;
        _blksizeLabel.IsVisible = blksize;
        if (!record)
        {
            _recfm.Text = string.Empty;
            _lrecl.Text = string.Empty;
        }

        if (!blksize)
        {
            _blksize.Text = string.Empty;
        }

        _dataSetLabel.Text = DataSetLabel(host);
        if (_running == null)
        {
            _status.Text = ReadyHint(host);
        }
    }

    /// <summary>
    /// Gets the status line's text: the outcome of the last action.
    /// </summary>
    public string StatusText => _status.Text ?? string.Empty;

    /// <summary>
    /// Gets whether a transfer is running.
    /// </summary>
    public bool IsBusy => _running != null;

    /// <summary>
    /// Gets the window that showed the last View, or null.
    /// </summary>
    public HostFileViewWindow? LastViewWindow { get; private set; }

    /// <summary>
    /// Fills the fields, for a test or for a caller that knows them already.
    /// </summary>
    /// <param name="dataSet">
    /// The host data set.
    /// </param>
    /// <param name="binary">
    /// True for Binary, false for Text.
    /// </param>
    /// <param name="recfm">
    /// RECFM, or empty.
    /// </param>
    /// <param name="lrecl">
    /// LRECL, or empty.
    /// </param>
    /// <param name="blksize">
    /// BLKSIZE, or empty.
    /// </param>
    public void Fill(string dataSet, bool binary, string recfm, string lrecl, string blksize)
    {
        _dataSet.Text = dataSet;
        _mode.SelectedIndex = binary ? 1 : 0;
        _recfm.Text = recfm;
        _lrecl.Text = lrecl;
        _blksize.Text = blksize;
    }

    /// <summary>
    /// View: receives the data set as text and shows it in a new read-only window.
    /// </summary>
    /// <returns>
    /// A task that ends with the action.
    /// </returns>
    public async Task ViewAsync()
    {
        HostFileTransferHost host = SelectedHost;
        HostFilesOutcome? outcome = await RunAsync(token => HostFileTransfer.ViewAsync(_session, host, _dataSet.Text, HostFileTransfer.DefaultTimeoutMs, token)).ConfigureAwait(true);
        if (outcome != null && outcome.Success && outcome.Text != null)
        {
            LastViewWindow = new HostFileViewWindow((_dataSet.Text ?? string.Empty).Trim(), outcome.Text);
            LastViewWindow.Show();
        }
    }

    /// <summary>
    /// Download: receives the data set into a PC file.
    /// </summary>
    /// <param name="path">
    /// The PC file, replaced or added to only when the transfer is complete.
    /// </param>
    /// <returns>
    /// A task that ends with the action.
    /// </returns>
    public async Task DownloadAsync(string path)
    {
        bool binary = _mode.SelectedIndex == 1;
        HostFileTransferHost host = SelectedHost;
        if (_running != null)
        {
            return;
        }

        // A PC file already there: Replace, Append or Cancel (Ronny, 30 November 2026), the
        // window's side of HOSTRECEIVE's exists= (HostFileTransfer.ExistingPcFileChoice).
        ExistingPcFile ifExists = ExistingPcFile.Replace;
        if (System.IO.File.Exists(path))
        {
            string? notReady = await HostFileTransfer.CheckReadyAsync(_session, host).ConfigureAwait(true);
            if (notReady != null)
            {
                _status.Text = notReady;
                return;
            }

            string question = "The PC file " + path + " is already there. Replace it, or append the data set to its end?";
            ifExists = await ChooseForExistingFileAsync(question).ConfigureAwait(true);
            if (ifExists == ExistingPcFile.Refuse)
            {
                _status.Text = "Nothing was sent: the PC file " + path + " is already there.";
                return;
            }
        }

        await RunAsync(token => HostFileTransfer.DownloadAsync(_session, host, _dataSet.Text, binary, path, ifExists, HostFileTransfer.DefaultTimeoutMs, token)).ConfigureAwait(true);
    }

    /// <summary>
    /// Gets or sets how the window asks what to do with a PC file a download would land on: the
    /// argument is the question, the answer Replace, Append or Refuse (Cancel). Shows
    /// <see cref="ConfirmReplaceDialog"/> with Append unless a test sets its own.
    /// </summary>
    public Func<string, Task<ExistingPcFile>> ChooseForExistingFileAsync { get; set; }

    /// <summary>
    /// Gets or sets how the window asks before a transfer replaces something; the argument is
    /// the sentence from HostFileTransfer.WhatWouldBeReplaced, the answer true for Replace.
    /// Shows <see cref="ConfirmReplaceDialog"/> unless a test sets its own.
    /// </summary>
    public Func<string, Task<bool>> ConfirmReplaceAsync { get; set; }

    // Asks when something would be replaced, after the READY check (nobody should answer a
    // question only to be told to go to READY). False, with the reason on the status line, when
    // nothing is to run. The transfer itself checks READY again: the screen can change while the
    // question is open.
    private async Task<bool> AgreedToReplaceAsync(string? replaced)
    {
        if (replaced == null)
        {
            return true;
        }

        string? notReady = await HostFileTransfer.CheckReadyAsync(_session, SelectedHost).ConfigureAwait(true);
        if (notReady != null)
        {
            _status.Text = notReady;
            return false;
        }

        if (await ConfirmReplaceAsync(replaced).ConfigureAwait(true))
        {
            return true;
        }

        _status.Text = "Nothing was sent: " + replaced;
        return false;
    }

    /// <summary>
    /// Upload: sends a PC file to the data set.
    /// </summary>
    /// <param name="path">
    /// The PC file to send.
    /// </param>
    /// <returns>
    /// A task that ends with the action.
    /// </returns>
    public async Task UploadAsync(string path)
    {
        bool binary = _mode.SelectedIndex == 1;
        string? recfm = _recfm.Text;
        string? lrecl = _lrecl.Text;
        string? blksize = _blksize.Text;
        string dataSet = (_dataSet.Text ?? string.Empty).Trim();
        HostFileTransferHost host = SelectedHost;

        // The window has no APPEND, so every upload may replace a data set, and RetroTerm cannot
        // tell beforehand whether one is there (HostFileTransfer.WhatWouldBeReplaced): it asks
        // every time.
        if (_running != null || !await AgreedToReplaceAsync(HostFileTransfer.WhatWouldBeReplaced(true, dataSet, path, string.Empty)).ConfigureAwait(true))
        {
            return;
        }

        await RunAsync(token => HostFileTransfer.UploadAsync(_session, host, _dataSet.Text, binary, path, recfm, lrecl, blksize, true, HostFileTransfer.DefaultTimeoutMs, token)).ConfigureAwait(true);
    }

    private static TextBlock Label(string text)
    {
        var block = new TextBlock { Text = text, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap };
        block[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("PrimaryTextBrush");
        return block;
    }

    private static TextBlock AddField(Grid grid, int column, string name, TextBox box)
    {
        TextBlock label = Label(name);
        label.Margin = new Thickness(column == 0 ? 0 : 12, 0, 6, 0);
        label.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(label, column);
        Grid.SetColumn(box, column + 1);
        grid.Children.Add(label);
        grid.Children.Add(box);
        return label;
    }

    // The one way an action runs: one at a time, buttons off while it runs, the outcome on the
    // status line. Null when nothing ran because another action was running.
    private async Task<HostFilesOutcome?> RunAsync(Func<CancellationToken, Task<HostFilesOutcome>> action)
    {
        if (_running != null)
        {
            return null;
        }

        _running = new CancellationTokenSource();
        SetBusy(true);
        _status.Text = "Working ...";

        // The bytes moved so far, from the session (RetroIO IndFileTransfer.Progress, raised on the
        // session thread), onto the status line on the UI thread. A late one that lands after the
        // outcome is dropped: RunAsync has ended by then.
        Action<long> onProgress = bytes => Dispatcher.UIThread.Post(() =>
        {
            if (_running != null)
            {
                _status.Text = ProgressText(bytes);
            }
        });
        _session.HostFileTransferProgress += onProgress;
        try
        {
            HostFilesOutcome outcome = await action(_running.Token).ConfigureAwait(true);
            _status.Text = outcome.Message;
            return outcome;
        }
        finally
        {
            _session.HostFileTransferProgress -= onProgress;
            _running.Dispose();
            _running = null;
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy)
    {
        _host.IsEnabled = !busy;
        _view.IsEnabled = !busy;
        _download.IsEnabled = !busy;
        _upload.IsEnabled = !busy;
        _cancel.IsEnabled = busy;
    }

    // The READY check comes before the file picker too, so nobody picks a file only to be told
    // to go to READY. The action checks again: the screen can change while the picker is open.
    private async Task<bool> ReadyBeforePickingAsync()
    {
        HostFileTransferHost host = SelectedHost;
        if (await HostFileTransfer.IsAtReadyAsync(_session, host).ConfigureAwait(true))
        {
            return true;
        }

        _status.Text = HostFileTransfer.NotAtReadyMessageFor(host);
        return false;
    }

    private Task OnViewClickAsync()
    {
        return ViewAsync();
    }

    private async Task OnDownloadClickAsync()
    {
        if (_running != null || !await ReadyBeforePickingAsync().ConfigureAwait(true))
        {
            return;
        }

        // The picker asks before overwriting (every save picker must: SaveFilePickerOverwritePromptTests,
        // GTK on Linux). Saying yes there only lets the file be chosen; what then happens to it -
        // Replace, Append or Cancel - is asked next, by RetroTerm's own question.
        IStorageFile? target = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { Title = "PC file to write", ShowOverwritePrompt = true }).ConfigureAwait(true);
        if (target != null)
        {
            await DownloadAsync(target.Path.LocalPath).ConfigureAwait(true);
        }
    }

    private async Task OnUploadClickAsync()
    {
        if (_running != null || !await ReadyBeforePickingAsync().ConfigureAwait(true))
        {
            return;
        }

        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "PC file to send", AllowMultiple = false }).ConfigureAwait(true);
        if (files != null && files.Count > 0)
        {
            await UploadAsync(files[0].Path.LocalPath).ConfigureAwait(true);
        }
    }
}

/// <summary>
/// The read-only text of a host data set, from View in the IBM Host Files window.
/// </summary>
public sealed class HostFileViewWindow : Window
{
    /// <summary>
    /// Builds the window.
    /// </summary>
    /// <param name="dataSet">
    /// The data set name, for the title.
    /// </param>
    /// <param name="text">
    /// The data set's text.
    /// </param>
    public HostFileViewWindow(string dataSet, string text)
    {
        Title = dataSet;
        Width = 760;
        Height = 520;
        MinWidth = 480;
        MinHeight = 300;
        this[!BackgroundProperty] = new DynamicResourceExtension("WindowBackgroundBrush");
        Content = new TextBox
        {
            Name = "ContentBox",
            Text = text,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            FontFamily = new FontFamily("Cascadia Mono,Consolas,monospace"),
            Margin = new Thickness(8),
        };
    }

    /// <summary>
    /// Gets the text shown.
    /// </summary>
    public string Text => ((TextBox)Content!).Text ?? string.Empty;
}
