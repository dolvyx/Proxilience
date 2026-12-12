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
  String get navProxy => 'Proxy';

  @override
  String get navRules => 'Rules';

  @override
  String get navSettings => 'Settings';

  @override
  String get androidVpnStub => 'Android VpnService channel ready (libbox TBD)';

  @override
  String get iosNeStub => 'iOS Network Extension stub (signing required)';
}
