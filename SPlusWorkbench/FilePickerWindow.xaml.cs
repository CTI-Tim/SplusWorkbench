using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Enumeration;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SPlusWorkbench;

/// <summary>Defines what the file picker is allowed to return.</summary>
public enum FilePickerMode { Open, Save, Folder }

/// <summary>
/// A reusable themed file picker. Directory enumeration uses the file system.
/// File icons are resolved by type rather than from the actual files.
/// </summary>
public partial class FilePickerWindow : Window
{
    private sealed record Place(string Name, string Path);
    private sealed record FileFilter(string Name, string Patterns);
    private sealed record Entry(string Name, string Path, bool IsFolder, DateTime Modified, long Length, ImageSource Icon)
    {
        public string Type
        {
            get
            {
                if (IsFolder) return "Folder";
                string extension = System.IO.Path.GetExtension(Name);
                if (extension.Equals(".usp", StringComparison.OrdinalIgnoreCase)) return "SIMPL+ module";
                if (extension.Equals(".usl", StringComparison.OrdinalIgnoreCase)) return "SIMPL+ library";
                return extension.Length == 0 ? "File" : extension;
            }
        }
        public string ModifiedText => Modified.ToString("g", CultureInfo.CurrentCulture);
        public string SizeText => IsFolder ? "" : Math.Ceiling(Length / 1024.0).ToString("N0") + " KB";
    }

    private readonly WorkbenchSettings settings;
    private readonly string purpose;
    private readonly FilePickerMode mode;
    private readonly string defaultExtension;
    private readonly List<string> back = new List<string>();
    private readonly List<string> forward = new List<string>();
    private List<Entry> entries = new List<Entry>();
    private string folder = "";
    private string? acceptedFolder;
    private int navigationVersion;
    private bool loading;
    private bool closed;
    private bool updatingSelection;
    private bool selectionName;
    private string sortColumn = "Name";
    private bool sortDescending;

    public string[] FileNames { get; private set; } = Array.Empty<string>();
    public string FileName => FileNames.Length == 0 ? "" : FileNames[0];

    /// <summary>
    /// Creates a picker for an operation. A purpose key remembers its last visited
    /// folder independently of other operations, without changing the process directory.
    /// Filters use the normal description|pattern format.
    /// </summary>
    public FilePickerWindow(Window owner, WorkbenchSettings settings, string purpose,
        FilePickerMode mode, string title, string filters = "All files|*",
        bool multiselect = false, string? initialDirectory = null,
        string fileName = "", string defaultExtension = "", int filterIndex = 0)
    {
        this.settings = settings;
        this.purpose = purpose;
        this.mode = mode;
        this.defaultExtension = defaultExtension;
        FilePickerIcons.Initialize();
        InitializeComponent();
        Owner = owner;
        Title = title;
        AcceptButton.Content = mode == FilePickerMode.Save ? "Save" :
            mode == FilePickerMode.Folder ? "Select folder" : "Open";
        Files.SelectionMode = multiselect && mode == FilePickerMode.Open ? SelectionMode.Extended : SelectionMode.Single;
        NameLabel.Text = mode == FilePickerMode.Folder ? "Folder:" : "File name:";
        NameBox.Text = fileName;
        FilterBox.Visibility = mode == FilePickerMode.Folder ? Visibility.Collapsed : Visibility.Visible;
        List<FileFilter> fileFilters = new List<FileFilter>();
        string[] parts = filters.Split('|');
        for (int i = 0; i + 1 < parts.Length; i += 2)
            fileFilters.Add(new FileFilter(parts[i], parts[i + 1]));
        if (fileFilters.Count == 0)
            fileFilters.Add(new FileFilter("All files", "*"));
        FilterBox.ItemsSource = fileFilters;
        FilterBox.SelectedIndex = Math.Clamp(filterIndex, 0, fileFilters.Count - 1);
        NameBox.TextChanged += NameChanged;
        Loaded += async delegate
        {
            WindowPlacement.Restore(this, settings.FilePickerPlacement);
            PopulatePlaces();
            await OpenInitialFolderAsync(initialDirectory);
        };
    }

    private async Task OpenInitialFolderAsync(string? initialDirectory)
    {
        List<string> candidates = new List<string>();
        AddCandidate(candidates, initialDirectory);
        string? remembered = FilePickerHistory.Load(purpose);
        AddCandidate(candidates, remembered);
        settings.PickerFolders.TryGetValue(purpose, out string? previous);
        if (purpose != "OpenSource" || remembered != null)
            AddCandidate(candidates, previous);

        // Existing users may have opened modules from Explorer or Recent Files,
        // before the custom picker ever had a chance to remember a location.
        // On migration prefer the last opened source over an old Open folder.
        if (purpose == "OpenSource" || purpose == "SaveSource")
        {
            foreach (string file in RecentFileHistory.Load())
                AddCandidate(candidates, Path.GetDirectoryName(file));
        }
        AddCandidate(candidates, previous);
        AddCandidate(candidates, HomeFolder());
        AddCandidate(candidates, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        foreach (string candidate in candidates)
        {
            int expectedVersion = navigationVersion + 1;
            if (await NavigateAsync(candidate, false) || closed || navigationVersion != expectedVersion)
                return;
        }
    }

    private static void AddCandidate(List<string> candidates, string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path)) return;
        foreach (string candidate in candidates)
            if (string.Equals(candidate, path, StringComparison.OrdinalIgnoreCase)) return;
        candidates.Add(path);
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel) return;
        settings.FilePickerPlacement = WindowPlacement.Capture(this) ?? settings.FilePickerPlacement;
        string visited = acceptedFolder ?? folder;
        if (visited.Length == 0) return;
        settings.PickerFolders[purpose] = visited;
        settings.PickerRecentFolders.RemoveAll(p => string.Equals(p, visited, StringComparison.OrdinalIgnoreCase));
        settings.PickerRecentFolders.Insert(0, visited);
        if (settings.PickerRecentFolders.Count > 8)
            settings.PickerRecentFolders.RemoveRange(8, settings.PickerRecentFolders.Count - 8);
        try
        {
            // Remember the directory even if the user pressed Cancel, and do
            // not wait for the main editor to exit before writing it to disk.
            FilePickerHistory.Record(purpose, visited);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not save the last folder.\n" + ex.Message,
                Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        closed = true;
        navigationVersion++;
        base.OnClosed(e);
    }

    private static string HomeFolder()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        return string.IsNullOrWhiteSpace(home) ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) : home;
    }

    private void PopulatePlaces()
    {
        List<Place> places = new List<Place>();
        AddPlace(places, "Documents", HomeFolder());
        AddPlace(places, "Desktop", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        AddPlace(places, "Downloads", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
        AddPlace(places, "Home", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        foreach (string favorite in settings.PickerFavoriteFolders)
            AddPlace(places, "★ " + PlaceName(favorite), favorite);
        foreach (string recent in settings.PickerRecentFolders)
            AddPlace(places, PlaceName(recent), recent);
        foreach (string drive in Environment.GetLogicalDrives())
            AddPlace(places, drive, drive);
        Places.ItemsSource = places;
    }

    private static string PlaceName(string path)
    {
        string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        return string.IsNullOrEmpty(name) ? path : name;
    }

    private void FavoriteClick(object sender, RoutedEventArgs e)
    {
        if (loading || folder.Length == 0) return;
        int removed = settings.PickerFavoriteFolders.RemoveAll(p => string.Equals(p, folder, StringComparison.OrdinalIgnoreCase));
        if (removed == 0) settings.PickerFavoriteFolders.Add(folder);
        PopulatePlaces();
        UpdateFavoriteButton();
    }

    private void UpdateFavoriteButton()
    {
        bool favorite = settings.PickerFavoriteFolders.Exists(p => string.Equals(p, folder, StringComparison.OrdinalIgnoreCase));
        FavoriteButton.Content = favorite ? "Remove favorite" : "Add favorite";
        FavoriteButton.IsEnabled = folder.Length > 0;
    }

    private static void AddPlace(List<Place> places, string name, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        foreach (Place place in places)
            if (string.Equals(place.Path, path, StringComparison.OrdinalIgnoreCase)) return;
        places.Add(new Place(string.IsNullOrWhiteSpace(name) ? path : name, path));
    }

    private static List<Entry> ReadFolder(string path)
    {
        List<Entry> result = new List<Entry>();
        foreach (FileSystemInfo item in new DirectoryInfo(path).EnumerateFileSystemInfos())
        {
            bool isFolder = item is DirectoryInfo;
            try
            {
                if ((item.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0)
                    continue;
                result.Add(new Entry(item.Name, item.FullName, isFolder, item.LastWriteTime,
                    item is FileInfo file ? file.Length : 0, FilePickerIcons.Get(item.Name, isFolder)));
            }
            catch (IOException) { /* A file may disappear during enumeration. */ }
            catch (UnauthorizedAccessException) { /* Do not open files merely to list them. */ }
        }
        return result;
    }

    private async Task<bool> NavigateAsync(string path, bool rememberHistory = true)
    {
        int version = ++navigationVersion;
        loading = true;
        AcceptButton.IsEnabled = false;
        Status.Text = "Reading folder...";
        try
        {
            string expanded = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
            string absolute = Path.GetFullPath(expanded, folder.Length > 0 ? folder : HomeFolder());
            List<Entry> next = await Task.Run(() => ReadFolder(absolute));
            if (closed || version != navigationVersion) return false;
            if (rememberHistory && folder.Length > 0 && !string.Equals(folder, absolute, StringComparison.OrdinalIgnoreCase))
            {
                back.Add(folder);
                forward.Clear();
            }
            folder = absolute;
            entries = next;
            PathBox.Text = folder;
            SearchBox.Clear();
            if (selectionName || mode == FilePickerMode.Folder) NameBox.Clear();
            selectionName = false;
            RefreshList();
            return true;
        }
        catch (Exception ex)
        {
            if (!closed && version == navigationVersion)
                Status.Text = "Cannot open folder: " + ex.Message;
            return false;
        }
        finally
        {
            if (!closed && version == navigationVersion)
            {
                loading = false;
                AcceptButton.IsEnabled = folder.Length > 0;
                BackButton.IsEnabled = back.Count > 0;
                ForwardButton.IsEnabled = forward.Count > 0;
                UpdateFavoriteButton();
            }
        }
    }

    private void RefreshList()
    {
        if (Files == null || SearchBox == null || FilterBox == null || Status == null || NameBox == null) return;
        string search = SearchBox.Text.Trim();
        FileFilter? filter = FilterBox.SelectedItem as FileFilter;
        List<Entry> visible = new List<Entry>();
        foreach (Entry entry in entries)
        {
            if (!entry.Name.Contains(search, StringComparison.OrdinalIgnoreCase)) continue;
            if (!entry.IsFolder && (mode == FilePickerMode.Folder || !MatchesFilter(entry.Name, filter))) continue;
            visible.Add(entry);
        }
        visible.Sort(CompareEntries);
        updatingSelection = true;
        if (selectionName) NameBox.Clear();
        selectionName = false;
        Files.ItemsSource = visible;
        updatingSelection = false;
        Status.Text = visible.Count + " items";
    }

    private static bool MatchesFilter(string name, FileFilter? filter)
    {
        if (filter == null) return true;
        foreach (string pattern in filter.Patterns.Split(';'))
            if (pattern == "*.*" || FileSystemName.MatchesSimpleExpression(pattern.Trim(), name, true)) return true;
        return false;
    }

    private int CompareEntries(Entry a, Entry b)
    {
        if (a.IsFolder != b.IsFolder) return a.IsFolder ? -1 : 1;
        int value = sortColumn switch
        {
            "Date modified" => a.Modified.CompareTo(b.Modified),
            "Type" => StringComparer.CurrentCultureIgnoreCase.Compare(a.Type, b.Type),
            "Size" => a.Length.CompareTo(b.Length),
            _ => 0
        };
        if (value == 0) value = StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name);
        return sortDescending ? -Math.Sign(value) : Math.Sign(value);
    }

    private void ColumnClicked(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not GridViewColumnHeader header || header.Content is not string name) return;
        sortDescending = sortColumn == name && !sortDescending;
        sortColumn = name;
        RefreshList();
    }

    private void SearchChanged(object sender, TextChangedEventArgs e) => RefreshList();
    private void FilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (mode == FilePickerMode.Save && NameBox != null &&
            e.RemovedItems.Count > 0 && e.RemovedItems[0] is FileFilter oldFilter &&
            FilterBox.SelectedItem is FileFilter nextFilter)
        {
            string oldPattern = oldFilter.Patterns.Split(';')[0];
            string nextPattern = nextFilter.Patterns.Split(';')[0];
            if (oldPattern.StartsWith("*.") && nextPattern.StartsWith("*.") &&
                NameBox.Text.EndsWith(oldPattern.Substring(1), StringComparison.OrdinalIgnoreCase))
                NameBox.Text = NameBox.Text.Substring(0, NameBox.Text.Length - oldPattern.Length + 1) + nextPattern.Substring(1);
        }
        RefreshList();
    }
    private async void GoClick(object sender, RoutedEventArgs e) => await NavigateAsync(PathBox.Text);
    private async void RefreshClick(object sender, RoutedEventArgs e)
    {
        if (folder.Length > 0) await NavigateAsync(folder, false);
    }
    private async void UpClick(object sender, RoutedEventArgs e)
    {
        if (folder.Length == 0) return;
        DirectoryInfo? parent = Directory.GetParent(folder);
        if (parent != null) await NavigateAsync(parent.FullName);
    }

    private async void BackClick(object sender, RoutedEventArgs e) => await MoveHistoryAsync(back, forward);
    private async void ForwardClick(object sender, RoutedEventArgs e) => await MoveHistoryAsync(forward, back);

    private async Task MoveHistoryAsync(List<string> from, List<string> to)
    {
        if (loading || from.Count == 0) return;
        string previous = folder;
        string target = from[from.Count - 1];
        if (await NavigateAsync(target, false))
        {
            from.RemoveAt(from.Count - 1);
            to.Add(previous);
            BackButton.IsEnabled = back.Count > 0;
            ForwardButton.IsEnabled = forward.Count > 0;
        }
    }

    private async void PlaceSelected(object sender, SelectionChangedEventArgs e)
    {
        if (Places.SelectedItem is not Place place) return;
        Places.SelectedItem = null;
        await NavigateAsync(place.Path);
    }

    private async void PathKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        await NavigateAsync(PathBox.Text);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Alt)
        {
            if (e.SystemKey == Key.Left) BackClick(this, e);
            else if (e.SystemKey == Key.Right) ForwardClick(this, e);
            else if (e.SystemKey == Key.Up) UpClick(this, e);
            else { base.OnPreviewKeyDown(e); return; }
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }

    private void NameChanged(object sender, TextChangedEventArgs e)
    {
        if (!updatingSelection) selectionName = false;
    }

    private void FileSelected(object sender, SelectionChangedEventArgs e)
    {
        if (updatingSelection || NameBox == null) return;
        if (Files.SelectedItem is not Entry entry)
        {
            if (selectionName) NameBox.Clear();
            selectionName = false;
            return;
        }
        if (entry.IsFolder && mode == FilePickerMode.Save) return;
        updatingSelection = true;
        NameBox.Text = Files.SelectedItems.Count > 1 ? Files.SelectedItems.Count + " files selected" : entry.Name;
        selectionName = true;
        updatingSelection = false;
    }

    private async void FileDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source ||
            ItemsControl.ContainerFromElement(Files, source) is not ListViewItem) return;
        await ActivateSelectionAsync();
    }

    private async void FileKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        await ActivateSelectionAsync();
    }

    private async Task ActivateSelectionAsync()
    {
        if (Files.SelectedItems.Count == 1 && Files.SelectedItem is Entry entry && entry.IsFolder)
            await NavigateAsync(entry.Path);
        else
            await AcceptAsync();
    }

    private async void AcceptClick(object sender, RoutedEventArgs e) => await AcceptAsync();

    private async Task AcceptAsync()
    {
        if (loading || folder.Length == 0) return;
        int version = navigationVersion;
        loading = true;
        AcceptButton.IsEnabled = false;
        try
        {
            List<string> paths = new List<string>();
            if (selectionName && Files.SelectedItems.Count > 0 && mode == FilePickerMode.Open)
            {
                foreach (Entry entry in Files.SelectedItems)
                {
                    if (entry.IsFolder)
                    {
                        if (Files.SelectedItems.Count == 1) await NavigateAsync(entry.Path);
                        else Status.Text = "Select files only.";
                        return;
                    }
                    paths.Add(entry.Path);
                }
            }
            else
            {
                string name = NameBox.Text.Trim().Trim('"');
                if (name.Length == 0 && mode != FilePickerMode.Folder)
                {
                    if (Files.SelectedItem is Entry selected && selected.IsFolder)
                        await NavigateAsync(selected.Path);
                    else Status.Text = "Enter a file name.";
                    return;
                }
                string path = name.Length == 0 ? folder : Path.GetFullPath(Environment.ExpandEnvironmentVariables(name), folder);
                if (mode != FilePickerMode.Folder && await Task.Run(() => Directory.Exists(path)))
                {
                    if (!closed && version == navigationVersion) await NavigateAsync(path);
                    return;
                }
                if (closed || version != navigationVersion) return;
                if (mode == FilePickerMode.Save && !Path.HasExtension(path))
                {
                    string extension = defaultExtension;
                    if (FilterBox.SelectedItem is FileFilter filter)
                    {
                        string pattern = filter.Patterns.Split(';')[0];
                        if (pattern.StartsWith("*.") && !pattern.Substring(2).Contains('*') && !pattern.Contains('?'))
                            extension = pattern.Substring(1);
                    }
                    path += extension;
                }
                paths.Add(path);
            }

            foreach (string path in paths)
            {
                if (mode == FilePickerMode.Open && !await Task.Run(() => File.Exists(path)))
                    throw new IOException("File not found: " + path);
                if (mode == FilePickerMode.Folder && !await Task.Run(() => Directory.Exists(path)))
                    throw new IOException("Folder not found: " + path);
                if (mode == FilePickerMode.Save)
                {
                    if (!await Task.Run(() => Directory.Exists(Path.GetDirectoryName(path))))
                        throw new IOException("The destination folder does not exist.");
                    bool exists = await Task.Run(() => File.Exists(path));
                    if (closed || version != navigationVersion) return;
                    if (exists && MessageBox.Show(this, "Replace the existing file?\n" + path,
                        Title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                        return;
                }
            }
            if (closed || version != navigationVersion) return;
            FileNames = paths.ToArray();
            acceptedFolder = mode == FilePickerMode.Folder ? FileName : Path.GetDirectoryName(FileName) ?? folder;
            DialogResult = true;
        }
        catch (Exception ex) { if (!closed && version == navigationVersion) Status.Text = ex.Message; }
        finally
        {
            if (!closed && version == navigationVersion)
            {
                loading = false;
                AcceptButton.IsEnabled = folder.Length > 0;
            }
        }
    }

    private async void NewFolderClick(object sender, RoutedEventArgs e)
    {
        if (loading || folder.Length == 0) return;
        // Use the same themed controls for the folder-name prompt.
        TextBox input = new TextBox { Margin = new Thickness(0, 8, 0, 8) };
        Button create = new Button { Content = "Create", IsDefault = true, MinWidth = 80 };
        Button cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 80, Margin = new Thickness(8, 0, 0, 0) };
        StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(create);
        buttons.Children.Add(cancel);
        StackPanel panel = new StackPanel { Margin = new Thickness(14) };
        panel.Children.Add(new TextBlock { Text = "Folder name:" });
        panel.Children.Add(input);
        panel.Children.Add(buttons);
        Window prompt = new Window { Owner = this, Title = "New folder", Width = 360, SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
            Icon = Icon, Content = panel };
        prompt.SetResourceReference(BackgroundProperty, "WorkbenchBackground");
        prompt.SetResourceReference(ForegroundProperty, "WorkbenchText");
        create.Click += delegate { prompt.DialogResult = true; };
        prompt.Loaded += delegate { input.Focus(); };
        if (prompt.ShowDialog() != true) return;
        try
        {
            string name = input.Text.Trim();
            if (name.Length == 0 || name == "." || name == ".." || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException("Enter a valid folder name.");
            string path = Path.Combine(folder, name);
            await Task.Run(() => Directory.CreateDirectory(path));
            if (!closed) await NavigateAsync(path);
        }
        catch (Exception ex) { if (!closed) Status.Text = ex.Message; }
    }
}
