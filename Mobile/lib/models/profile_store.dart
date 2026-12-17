import 'dart:convert';

import 'package:shared_preferences/shared_preferences.dart';

/// Lightweight mobile profile model mirrored after desktop `ProxyProfile`.
class TunnelProfile {
  TunnelProfile({
    required this.id,
    required this.name,
    this.link = '',
    this.summary = '',
    this.proxyAllTraffic = true,
    List<String>? bypassHosts,
  }) : bypassHosts = bypassHosts ?? <String>[];

  final String id;
  String name;
  String link;
  String summary;
  bool proxyAllTraffic;
  List<String> bypassHosts;

  Map<String, dynamic> toJson() => {
        'id': id,
        'name': name,
        'link': link,
        'summary': summary,
        'proxyAllTraffic': proxyAllTraffic,
        'bypassHosts': bypassHosts,
      };

  factory TunnelProfile.fromJson(Map<String, dynamic> json) => TunnelProfile(
        id: json['id'] as String? ?? DateTime.now().millisecondsSinceEpoch.toString(),
        name: json['name'] as String? ?? 'Profile',
        link: json['link'] as String? ?? '',
        summary: json['summary'] as String? ?? '',
        proxyAllTraffic: json['proxyAllTraffic'] as bool? ?? true,
        bypassHosts: (json['bypassHosts'] as List<dynamic>?)
                ?.map((e) => e.toString())
                .toList() ??
            <String>[],
      );
}

class ProfileStore {
  ProfileStore._();

  static const _profilesKey = 'profilesV1';
  static const _activeKey = 'activeProfileId';

  static Future<List<TunnelProfile>> loadProfiles() async {
    final prefs = await SharedPreferences.getInstance();
    final raw = prefs.getString(_profilesKey);
    if (raw == null || raw.isEmpty) {
      // Migrate single-link prefs into a Default profile.
      final link = prefs.getString('proxyLink') ?? '';
      final summary = prefs.getString('proxySummary') ?? '';
      final profile = TunnelProfile(
        id: 'default',
        name: 'Default',
        link: link,
        summary: summary.isEmpty ? (link.isEmpty ? '' : 'Imported') : summary,
      );
      await saveProfiles([profile], profile.id);
      return [profile];
    }
    final list = (jsonDecode(raw) as List<dynamic>)
        .map((e) => TunnelProfile.fromJson(Map<String, dynamic>.from(e as Map)))
        .toList();
    if (list.isEmpty) {
      final profile = TunnelProfile(id: 'default', name: 'Default');
      await saveProfiles([profile], profile.id);
      return [profile];
    }
    return list;
  }

  static Future<String?> activeId() async {
    final prefs = await SharedPreferences.getInstance();
    return prefs.getString(_activeKey);
  }

  static Future<void> saveProfiles(List<TunnelProfile> profiles, String? activeId) async {
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString(
      _profilesKey,
      jsonEncode(profiles.map((p) => p.toJson()).toList()),
    );
    if (activeId != null) {
      await prefs.setString(_activeKey, activeId);
      TunnelProfile? active;
      for (final p in profiles) {
        if (p.id == activeId) {
          active = p;
          break;
        }
      }
      active ??= profiles.isEmpty ? null : profiles.first;
      if (active != null) {
        await prefs.setString('proxyLink', active.link);
        await prefs.setString('proxySummary', active.summary);
      }
    }
  }

  static Future<TunnelProfile?> activeProfile() async {
    final profiles = await loadProfiles();
    if (profiles.isEmpty) return null;
    final id = await activeId();
    for (final p in profiles) {
      if (p.id == id) return p;
    }
    return profiles.first;
  }
}
