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
  String get navBypass => 'Обход';

  @override
  String get navSettings => 'Настройки';

  @override
  String get profileHint =>
      'Выберите профиль для работы, затем откройте «Изменить», чтобы настроить прокси, правила, обход и режим.';

  @override
  String get profileAdd => 'Новый профиль';

  @override
  String get profileSelect => 'Выбрать';

  @override
  String get profileEdit => 'Изменить';

  @override
  String get profileBack => 'К профилям';

  @override
  String get profileActive => 'Активный';

  @override
  String get profileTunnelFor => 'Туннель для';

  @override
  String get profileNeedSelect => 'Выберите профиль перед настройкой туннеля.';

  @override
  String get profileAllTraffic => 'Весь трафик через прокси';

  @override
  String get profileRename => 'Переименовать';

  @override
  String get profileDelete => 'Удалить';

  @override
  String get profileSave => 'Сохранить';

  @override
  String get bypassAdd => 'Добавить обход';

  @override
  String get bypassHint =>
      'Хосты и CIDR, которые обходят прокси для этого профиля.';

  @override
  String get rulesMobileHint =>
      'Мобильные туннели работают на всё устройство. Правила процессов и папок остаются в десктоп-приложении для этого профиля.';

  @override
  String get androidVpnStub => 'Android VpnService канал готов (libbox позже)';

  @override
  String get iosNeStub => 'iOS Network Extension stub (нужна подпись)';
}
