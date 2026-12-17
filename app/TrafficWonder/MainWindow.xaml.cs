using System.Windows;
using System.Windows.Input;

namespace TrafficWonder;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            Game.Focus();
            Game.Start();
        };
        PreviewKeyDown += (_, e) =>
        {
            if (Game.HandleKey(e.Key))
            {
                e.Handled = true;
            }
        };
        Closing += (_, _) => Game.Shutdown();
    }
}
