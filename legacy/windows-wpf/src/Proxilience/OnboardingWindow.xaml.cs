using System.Windows;
using Proxilience.Models;
using Proxilience.Services;
using Proxilience.Shared;

namespace Proxilience;

public partial class OnboardingWindow : Window
{
    private readonly AppConfig _config;
    private int _step;

    public OnboardingWindow(AppConfig config)
    {
        InitializeComponent();
        _config = config;
        HostBox.Text = config.Proxy.Host;
        UserBox.Text = config.Proxy.Username;
        PassBox.Password = config.Proxy.Password ?? string.Empty;
        AllTrafficBox.IsChecked = config.ProxyAllTraffic;
        AutostartBox.IsChecked = config.StartWithWindows;
        StartOnLaunchBox.IsChecked = config.StartProxyOnLaunch;
        ApplyLocalization();
        ShowStep(0);
    }

    private void ApplyLocalization()
    {
        Title = Loc.T("onboard.title");
        SkipButton.Content = Loc.T("onboard.skip");
        BackButton.Content = Loc.T("onboard.back");
        Step1Hint.Text = Loc.T("onboard.s1.hint");
        HostLabel.Text = Loc.T("onboard.host");
        UserLabel.Text = Loc.T("onboard.user");
        PassLabel.Text = Loc.T("onboard.pass");
        Step2Hint.Text = Loc.T("onboard.s2.hint");
        AllTrafficBox.Content = Loc.T("onboard.s2.all");
        Step2More.Text = Loc.T("onboard.s2.more");
        Step3Hint.Text = Loc.T("onboard.s3.hint");
        AutostartBox.Content = Loc.T("onboard.autostart");
        StartOnLaunchBox.Content = Loc.T("onboard.start");
    }

    private void ShowStep(int step)
    {
        _step = step;
        Step1.Visibility = step == 0 ? Visibility.Visible : Visibility.Collapsed;
        Step2.Visibility = step == 1 ? Visibility.Visible : Visibility.Collapsed;
        Step3.Visibility = step == 2 ? Visibility.Visible : Visibility.Collapsed;
        BackButton.Visibility = step > 0 ? Visibility.Visible : Visibility.Collapsed;
        StepTitle.Text = step switch
        {
            0 => Loc.T("onboard.s1"),
            1 => Loc.T("onboard.s2"),
            _ => Loc.T("onboard.s3")
        };
        NextButton.Content = step == 2 ? Loc.T("onboard.done") : Loc.T("onboard.next");
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (_step > 0)
        {
            ShowStep(_step - 1);
        }
    }

    private void Skip_Click(object sender, RoutedEventArgs e)
    {
        _config.OnboardingCompleted = true;
        DialogResult = true;
        Close();
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_step == 0)
        {
            _config.Proxy.Host = HostBox.Text.Trim();
            _config.Proxy.Username = UserBox.Text.Trim();
            _config.Proxy.Password = PassBox.Password;
            ProxyEndpointParser.Normalize(_config.Proxy);
            if (_config.Proxy.Protocol == ProxyProtocol.Socks5)
            {
                _config.Proxy.SocksPort = _config.Proxy.Port;
            }
            else
            {
                _config.Proxy.HttpPort = _config.Proxy.Port;
            }

            ShowStep(1);
            return;
        }

        if (_step == 1)
        {
            _config.ProxyAllTraffic = AllTrafficBox.IsChecked == true;
            ShowStep(2);
            return;
        }

        _config.StartWithWindows = AutostartBox.IsChecked == true;
        _config.StartProxyOnLaunch = StartOnLaunchBox.IsChecked == true;
        _config.OnboardingCompleted = true;
        _config.SyncActiveProfileFromProxy();
        DialogResult = true;
        Close();
    }
}
