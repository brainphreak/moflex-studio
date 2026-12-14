using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;

namespace MoflexStudio;

class App : Application
{
    public override void Initialize()
    {
        // the same look on every system: Fluent, light, compact, Inter (shipped with the app)
        RequestedThemeVariant = ThemeVariant.Light;
        Styles.Add(new FluentTheme { DensityStyle = DensityStyle.Compact });
        Styles.Add(new Style(x => x.OfType<TabItem>())
        {
            Setters =
            {
                new Setter(Avalonia.Controls.Primitives.TemplatedControl.FontSizeProperty, 13.0),
                new Setter(TabItem.MinHeightProperty, 30.0),
                new Setter(Avalonia.Controls.Primitives.TemplatedControl.PaddingProperty, new Thickness(10, 4)),
            }
        });
        // NumericUpDown: small spinner buttons (Fluent's are as wide as a 4-digit number), the text centred
        Styles.Add(new Style(x => x.OfType<ButtonSpinner>().Template().OfType<RepeatButton>())
        {
            Setters = { new Setter(Layoutable.MinWidthProperty, 0.0), new Setter(Layoutable.WidthProperty, 18.0), new Setter(Avalonia.Controls.Primitives.TemplatedControl.PaddingProperty, new Thickness(0)) }
        });
        Styles.Add(new Style(x => x.OfType<NumericUpDown>()) { Setters = { new Setter(NumericUpDown.VerticalContentAlignmentProperty, Avalonia.Layout.VerticalAlignment.Center), new Setter(NumericUpDown.MinHeightProperty, 26.0) } });
        Styles.Add(new Style(x => x.OfType<TextBox>()) { Setters = { new Setter(TextBox.MinHeightProperty, 26.0) } });
        Styles.Add(new Style(x => x.OfType<ComboBox>()) { Setters = { new Setter(ComboBox.MinHeightProperty, 26.0) } });
        Styles.Add(new Style(x => x.OfType<Button>()) { Setters = { new Setter(Button.MinHeightProperty, 26.0) } });
        Styles.Add(new Style(x => x.OfType<CheckBox>()) { Setters = { new Setter(CheckBox.MinHeightProperty, 24.0) } });
        Styles.Add(new Style(x => x.OfType<RadioButton>()) { Setters = { new Setter(RadioButton.MinHeightProperty, 24.0) } });
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)
        {
            d.ShutdownMode = ShutdownMode.OnMainWindowClose;
            d.MainWindow = new MainWindow();
            // Cmd+Q / logout: the running job is stopped and the queue saved, as when the window is closed
            d.ShutdownRequested += (s, e) => MainWindow.Instance?.OnClosing();
            d.Exit += (s, e) => MainWindow.Instance?.OnClosing();
        }
        base.OnFrameworkInitializationCompleted();
    }
}

static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        Paths.Init();
        AppDomain.CurrentDomain.UnhandledException += (s, e) => MainWindow.Report(e.ExceptionObject as Exception ?? new Exception("unknown error"), true);
        TaskScheduler.UnobservedTaskException += (s, e) => { MainWindow.Report(e.Exception, false); e.SetObserved(); };
        Dispatcher.UIThread.UnhandledException += (s, e) => { MainWindow.Report(e.Exception, false); e.Handled = true; };
        AppDomain.CurrentDomain.ProcessExit += (s, e) => { try { MainWindow.Instance?.OnClosing(); } catch { } };
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont()
            .With(new FontManagerOptions { DefaultFamilyName = "fonts:Inter#Inter" })
            .StartWithClassicDesktopLifetime(args);
    }
}
