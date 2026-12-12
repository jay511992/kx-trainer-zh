using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace KXTrainerV2.LangInstaller;

public partial class MainWindow : Window
{
    private const string PlaceholderPath = "例如：D:\\KXTrainerV2-Release";
    private const string AttributionMessage = "本汉化由卡卡提供。如有倒卖，请退款举报。";
    private bool _pathIsPlaceholder = true;

    public MainWindow()
    {
        InitializeComponent();
        ApplyPlaceholderStyle();
    }

    private void ApplyPlaceholderStyle()
    {
        if (_pathIsPlaceholder)
        {
            PathTextBox.Foreground = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0xA8, 0xB4, 0xC8));
        }
        else
        {
            PathTextBox.Foreground = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0xF0, 0xF4, 0xFA));
        }
    }

    private void PathTextBox_GotFocus(object sender, RoutedEventArgs e)
    {
        if (_pathIsPlaceholder)
        {
            PathTextBox.Text = string.Empty;
            _pathIsPlaceholder = false;
            ApplyPlaceholderStyle();
        }
    }

    private void PathTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(PathTextBox.Text))
        {
            PathTextBox.Text = PlaceholderPath;
            _pathIsPlaceholder = true;
            ApplyPlaceholderStyle();
        }

        Dispatcher.BeginInvoke(RefreshInstallState);
    }

    private void SetButtonStyle(Button button, string styleKey)
    {
        var style = (Style)FindResource(styleKey);
        if (!ReferenceEquals(button.Style, style))
        {
            button.Style = style;
        }
    }

    private void ApplyInstallState(bool installed)
    {
        if (installed)
        {
            InstallButton.Content = "安装成功";
            InstallButton.IsEnabled = false;
            LaunchButton.IsEnabled = true;
            SetButtonStyle(LaunchButton, "PrimaryButton");
        }
        else
        {
            InstallButton.Content = "开始安装";
            InstallButton.IsEnabled = true;
            LaunchButton.IsEnabled = false;
            SetButtonStyle(LaunchButton, "SecondaryButton");
        }
    }

    private void RefreshInstallState()
    {
        var kxRoot = NormalizeKxRoot(PathTextBox.Text);
        ApplyInstallState(DeployService.IsLocalizedInstalled(kxRoot));
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        var savedRoot = InstallerSettings.LoadKxRoot();
        var selectedRoot = FindNearbyKxRoot()
            ?? (DeployService.ValidateKxRoot(savedRoot ?? string.Empty) == null ? savedRoot : null);
        if (!string.IsNullOrWhiteSpace(selectedRoot))
        {
            PathTextBox.Text = selectedRoot;
            _pathIsPlaceholder = false;
            ApplyPlaceholderStyle();
            StatusTextBlock.Text = DeployService.IsLocalizedInstalled(selectedRoot)
                ? "已找到已汉化的 KX Trainer 目录，请点击「启动汉化」。"
                : "已找到 KX Trainer 目录，请点击「开始安装」。";
        }
        else
        {
            StatusTextBlock.Text = "请选择 KX Trainer 目录后点击「开始安装」。";
        }

        RefreshInstallState();
    }

    private static string? FindNearbyKxRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        for (var level = 0; level < 5 && directory != null; level++, directory = directory.Parent)
        {
            foreach (var candidate in new[]
                     {
                         directory.FullName,
                         Path.Combine(directory.FullName, "KXTrainerV2-Release-v4.3.1"),
                         Path.Combine(directory.FullName, "KXTrainerV2-Release")
                     })
            {
                if (DeployService.ValidateKxRoot(candidate) == null)
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private static string? NormalizeKxRoot(string? kxRoot)
    {
        if (string.IsNullOrWhiteSpace(kxRoot) || string.Equals(kxRoot, PlaceholderPath, StringComparison.Ordinal))
        {
            return null;
        }

        return kxRoot.Trim();
    }

    private static void RememberKxRoot(string? kxRoot)
    {
        var normalized = NormalizeKxRoot(kxRoot);
        if (normalized != null)
        {
            InstallerSettings.SaveKxRoot(normalized);
        }
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "选择 KX Trainer 根目录",
            Multiselect = false
        };

        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            PathTextBox.Text = dialog.FolderName;
            _pathIsPlaceholder = false;
            ApplyPlaceholderStyle();
            RememberKxRoot(dialog.FolderName);
            RefreshInstallState();
        }
    }

    private void InstallButton_Click(object sender, RoutedEventArgs e)
    {
        var kxRoot = NormalizeKxRoot(PathTextBox.Text);

        InstallButton.IsEnabled = false;
        LaunchButton.IsEnabled = false;

        var success = false;
        try
        {
            var result = DeployService.Install(kxRoot ?? string.Empty, moveSourceFiles: false);
            StatusTextBlock.Text = result.Message;
            success = result.Success;

            if (result.Success && !string.IsNullOrWhiteSpace(kxRoot))
            {
                var fullPath = Path.GetFullPath(kxRoot);
                PathTextBox.Text = fullPath;
                _pathIsPlaceholder = false;
                ApplyPlaceholderStyle();
                RememberKxRoot(fullPath);
            }
        }
        finally
        {
            ApplyInstallState(success);
        }
    }

    private void LaunchButton_Click(object sender, RoutedEventArgs e)
    {
        var kxRoot = NormalizeKxRoot(PathTextBox.Text);

        var error = DeployService.TryLaunchLocalized(kxRoot ?? string.Empty);
        if (error != null)
        {
            StatusTextBlock.Text = error;
            MessageBox.Show(error, "启动失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        StatusTextBlock.Text = "已启动汉化版 KX Trainer。";
        MessageBox.Show(
            AttributionMessage,
            "汉化说明",
            MessageBoxButton.OK,
            MessageBoxImage.Information);

        if (!string.IsNullOrWhiteSpace(kxRoot))
        {
            RememberKxRoot(kxRoot);
        }
    }
}
