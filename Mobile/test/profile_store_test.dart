import 'package:flutter_test/flutter_test.dart';
import 'package:proxilience/models/profile_store.dart';
import 'package:shared_preferences/shared_preferences.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  setUp(() {
    SharedPreferences.setMockInitialValues({});
  });

  test('migrates single proxyLink into Default profile', () async {
    SharedPreferences.setMockInitialValues({
      'proxyLink': 'socks5://127.0.0.1:1080',
      'proxySummary': 'socks5',
    });
    final profiles = await ProfileStore.loadProfiles();
    expect(profiles, hasLength(1));
    expect(profiles.first.name, 'Default');
    expect(profiles.first.link, 'socks5://127.0.0.1:1080');
    final active = await ProfileStore.activeProfile();
    expect(active?.id, profiles.first.id);
  });

  test('persists multiple profiles and active selection', () async {
    final a = TunnelProfile(id: 'a', name: 'Work', link: 'socks5://1.1.1.1:1080');
    final b = TunnelProfile(id: 'b', name: 'Home', link: 'http://2.2.2.2:8080');
    await ProfileStore.saveProfiles([a, b], 'b');
    final profiles = await ProfileStore.loadProfiles();
    expect(profiles.map((p) => p.name), ['Work', 'Home']);
    final active = await ProfileStore.activeProfile();
    expect(active?.id, 'b');
    expect(active?.link, 'http://2.2.2.2:8080');
  });

  test('defaults new profiles to full-tunnel mode', () {
    final profile = TunnelProfile(id: 'p1', name: 'Work');
    expect(profile.proxyAllTraffic, isTrue);
  });

  test('persists bypass hosts on a profile', () async {
    final a = TunnelProfile(
      id: 'a',
      name: 'Work',
      bypassHosts: ['example.com', '10.0.0.0/8'],
    );
    await ProfileStore.saveProfiles([a], 'a');
    final profiles = await ProfileStore.loadProfiles();
    expect(profiles.first.bypassHosts, ['example.com', '10.0.0.0/8']);
  });
}
