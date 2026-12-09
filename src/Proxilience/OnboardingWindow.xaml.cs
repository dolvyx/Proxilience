using System.Windows;
using Proxilience.Models;
using Proxilience.Services;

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
        ShowStep(0);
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
            0 => "Шаг 1 · Прокси",
            1 => "Шаг 2 · Кого проксировать",
            _ => "Шаг 3 · Запуск"
        };
        NextButton.Content = step == 2 ? "Готово" : "Далее";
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
