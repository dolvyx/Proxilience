// ignore: unused_import
import 'package:intl/intl.dart' as intl;
import 'app_localizations.dart';

// ignore_for_file: type=lint

/// The translations for Russian (`ru`).
class AppLocalizationsRu extends AppLocalizations {
  AppLocalizationsRu([String locale = 'ru']) : super(locale);

  @override
  String get appTitle => 'Proxilience';

  @override
  String get statusStopped => 'Остановлено';

  @override
  String get statusRunning => 'Работает';

  @override
  String get statusStub => 'Заглушка туннеля платформы';

  @override
  String get actionStart => 'Старт';

  @override
  String get actionStop => 'Стоп';

  @override
  String get actionPaste => 'Вставить конфиг';

  @override
  String get hintPaste => 'Вставьте proxy / WireGuard / URI';

  @override
  String get navProfiles => 'Профили';

  @override
  String get navProxy => 'Прокси';

  @override
  String get navRules => 'Правила';

  @override
  String get navSettings => 'Настройки';

  @override
  String get profileHint =>
      'Сначала выберите или создайте профиль. Настройки туннеля относятся к нему.';

  @override
  String get profileAdd => 'Новый профиль';

  @override
  String get profileSelect => 'Выбрать';

  @override
  String get profileActive => 'Активный';

  @override
  String get profileTunnelFor => 'Туннель для';

  @override
  String get profileNeedSelect => 'Выберите профиль перед настройкой туннеля.';

  @override
  String get profileAllTraffic => 'Весь трафик через прокси';

  @override
  String get androidVpnStub => 'Android VpnService канал готов (libbox позже)';

  @override
  String get iosNeStub => 'iOS Network Extension stub (нужна подпись)';
}
