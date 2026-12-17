// ignore: unused_import
import 'package:intl/intl.dart' as intl;
import 'app_localizations.dart';

// ignore_for_file: type=lint

/// The translations for English (`en`).
class AppLocalizationsEn extends AppLocalizations {
  AppLocalizationsEn([String locale = 'en']) : super(locale);

  @override
  String get appTitle => 'Proxilience';

  @override
  String get statusStopped => 'Stopped';

  @override
  String get statusRunning => 'Running';

  @override
  String get statusStub => 'Platform tunnel stub';

  @override
  String get actionStart => 'Start';

  @override
  String get actionStop => 'Stop';

  @override
  String get actionPaste => 'Paste config';

  @override
  String get hintPaste => 'Paste proxy / WireGuard / URI';

  @override
  String get navProfiles => 'Profiles';

  @override
  String get navProxy => 'Proxy';

  @override
  String get navRules => 'Rules';

  @override
  String get navBypass => 'Bypass';

  @override
  String get navSettings => 'Settings';

  @override
  String get profileHint =>
      'Select a profile to use, then open Edit to configure proxy, rules, bypass, and mode.';

  @override
  String get profileAdd => 'New profile';

  @override
  String get profileSelect => 'Select';

  @override
  String get profileEdit => 'Edit';

  @override
  String get profileBack => 'Back to profiles';

  @override
  String get profileActive => 'Active';

  @override
  String get profileTunnelFor => 'Tunnel for';

  @override
  String get profileNeedSelect => 'Select a profile before configuring the tunnel.';

  @override
  String get profileAllTraffic => 'All traffic through proxy';

  @override
  String get profileRename => 'Rename';

  @override
  String get profileDelete => 'Delete';

  @override
  String get profileSave => 'Save';

  @override
  String get bypassAdd => 'Add bypass host';

  @override
  String get bypassHint =>
      'Hosts and CIDRs that skip the proxy for this profile.';

  @override
  String get rulesMobileHint =>
      'Mobile tunnels are device-wide. Process and folder rules stay on the desktop app for this profile.';

  @override
  String get androidVpnStub => 'Android VpnService channel ready (libbox TBD)';

  @override
  String get iosNeStub => 'iOS Network Extension stub (signing required)';
}
