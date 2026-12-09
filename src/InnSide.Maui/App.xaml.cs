using Microsoft.Maui.Controls.PlatformConfiguration.AndroidSpecific;

namespace InnSide.Maui;

public partial class App : Microsoft.Maui.Controls.Application
{
    public App()
    {
        InitializeComponent();

        // MAUI defaults Android to adjustPan, which never shrinks the web view, so the keyboard covers
        // the message box. Resize (with MainPage's SafeAreaEdges="All") keeps it above the keyboard.
        this.On<Microsoft.Maui.Controls.PlatformConfiguration.Android>().UseWindowSoftInputModeAdjust(WindowSoftInputModeAdjust.Resize);
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new MainPage()) { Title = "InnSide" };
    }
}
