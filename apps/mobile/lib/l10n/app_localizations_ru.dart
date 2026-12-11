import 'app_localizations.dart';

class AppLocalizationsRu extends AppLocalizations {
  AppLocalizationsRu([super.locale = 'ru']);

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
  String get navProxy => 'Прокси';
  @override
  String get navRules => 'Правила';
  @override
  String get navSettings => 'Настройки';
  @override
  String get androidVpnStub =>
      'Android VpnService канал готов (libbox позже)';
  @override
  String get iosNeStub => 'iOS Network Extension stub (нужна подпись)';
}
