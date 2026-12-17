import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../l10n/app_localizations.dart';
import '../main.dart';
import '../models/profile_store.dart';
import '../services/tunnel_channel.dart';

class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key});

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  final _paste = TextEditingController();
  final _rename = TextEditingController();
  final _bypass = TextEditingController();
  int _tab = 0;
  int _editTab = 0;
  String _themeChoice = 'system';
  List<TunnelProfile> _profiles = [];
  String? _activeId;
  String? _editingId;

  TunnelChannel get tunnel => TunnelChannel.instance;

  TunnelProfile? get _active {
    if (_profiles.isEmpty) return null;
    for (final p in _profiles) {
      if (p.id == _activeId) return p;
    }
    return _profiles.first;
  }

  TunnelProfile? get _editing {
    if (_editingId == null) return null;
    for (final p in _profiles) {
      if (p.id == _editingId) return p;
    }
    return null;
  }

  Future<void> _refresh() async {
    await tunnel.init();
    final prefs = await SharedPreferences.getInstance();
    _themeChoice = prefs.getString('uiTheme') ?? 'system';
    _profiles = await ProfileStore.loadProfiles();
    _activeId = await ProfileStore.activeId() ?? _profiles.firstOrNull?.id;
    final active = _active;
    if (active != null && _paste.text.trim().isEmpty) {
      _paste.text = active.link;
    }
    if (mounted) setState(() {});
  }

  Future<void> _persist() async {
    await ProfileStore.saveProfiles(_profiles, _activeId);
  }

  @override
  void initState() {
    super.initState();
    _refresh();
  }

  @override
  void dispose() {
    _paste.dispose();
    _rename.dispose();
    _bypass.dispose();
    super.dispose();
  }

  Future<void> _setTheme(String value) async {
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString('uiTheme', value);
    themeMode.value = switch (value) {
      'light' => ThemeMode.light,
      'dark' => ThemeMode.dark,
      _ => ThemeMode.system,
    };
    setState(() => _themeChoice = value);
  }

  Future<void> _selectProfile(TunnelProfile profile) async {
    setState(() {
      _activeId = profile.id;
      _paste.text = profile.link;
    });
    await _persist();
  }

  Future<void> _openEdit(TunnelProfile profile) async {
    setState(() {
      _activeId = profile.id;
      _editingId = profile.id;
      _editTab = 0;
      _paste.text = profile.link;
      _rename.text = profile.name;
    });
    await _persist();
  }

  Future<void> _closeEdit() async {
    setState(() {
      _editingId = null;
      _tab = 0;
    });
  }

  Future<void> _addProfile() async {
    final profile = TunnelProfile(
      id: DateTime.now().millisecondsSinceEpoch.toString(),
      name: 'Profile ${_profiles.length + 1}',
    );
    setState(() {
      _profiles = [..._profiles, profile];
      _activeId = profile.id;
      _paste.text = '';
    });
    await _persist();
    await _openEdit(profile);
  }

  Future<void> _deleteEditing() async {
    final editing = _editing;
    if (editing == null || _profiles.length <= 1) return;
    final next = _profiles.where((p) => p.id != editing.id).toList();
    setState(() {
      _profiles = next;
      _activeId = next.first.id;
      _paste.text = next.first.link;
      _editingId = null;
      _tab = 0;
    });
    await _persist();
  }

  Future<void> _renameEditing() async {
    final editing = _editing;
    final name = _rename.text.trim();
    if (editing == null || name.isEmpty) return;
    setState(() => editing.name = name);
    await _persist();
  }

  Future<void> _openEditor(String type) async {
    final editing = _editing;
    if (editing == null) return;
    final link = await showDialog<String>(
      context: context,
      builder: (context) => _ProxyDialog(type: type),
    );
    if (link == null || link.isEmpty) return;
    editing.link = link;
    editing.summary = type;
    _paste.text = link;
    await _persist();
    setState(() {});
  }

  Future<void> _savePasteToEditing() async {
    final editing = _editing;
    if (editing == null) return;
    editing.link = _paste.text.trim();
    if (editing.summary.isEmpty && editing.link.isNotEmpty) {
      editing.summary = 'Custom';
    }
    await _persist();
  }

  Future<void> _addBypassHost() async {
    final editing = _editing;
    final host = _bypass.text.trim();
    if (editing == null || host.isEmpty) return;
    if (editing.bypassHosts.contains(host)) return;
    setState(() {
      editing.bypassHosts = [...editing.bypassHosts, host];
      _bypass.clear();
    });
    await _persist();
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final running = tunnel.running;
    final editing = _editing;
    final active = _active;

    if (editing != null) {
      return Scaffold(
        appBar: AppBar(
          leading: IconButton(
            icon: const Icon(Icons.arrow_back),
            tooltip: l10n.profileBack,
            onPressed: _closeEdit,
          ),
          title: Text('${l10n.profileEdit} · ${editing.name}'),
          actions: [
            Padding(
              padding: const EdgeInsets.only(right: 12),
              child: Chip(
                label: Text(running ? l10n.statusRunning : l10n.statusStopped),
              ),
            ),
          ],
        ),
        body: _profileEditBody(l10n, editing, running),
      );
    }

    return Scaffold(
      appBar: AppBar(
        title: Text(
          active == null
              ? '${l10n.appTitle} · 5.0.0'
              : '${l10n.appTitle} · ${active.name} · 5.0.0',
        ),
        actions: [
          Padding(
            padding: const EdgeInsets.only(right: 12),
            child: Chip(
              label: Text(running ? l10n.statusRunning : l10n.statusStopped),
            ),
          ),
        ],
      ),
      body: IndexedStack(
        index: _tab,
        children: [
          _profilesTab(l10n),
          _settingsTab(l10n),
        ],
      ),
      bottomNavigationBar: NavigationBar(
        selectedIndex: _tab,
        onDestinationSelected: (i) => setState(() => _tab = i),
        destinations: [
          NavigationDestination(
            icon: const Icon(Icons.person_outline),
            label: l10n.navProfiles,
          ),
          NavigationDestination(
            icon: const Icon(Icons.settings_outlined),
            label: l10n.navSettings,
          ),
        ],
      ),
    );
  }

  Widget _profilesTab(AppLocalizations l10n) {
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        Text(l10n.navProfiles, style: Theme.of(context).textTheme.titleMedium),
        const SizedBox(height: 8),
        Text(l10n.profileHint),
        const SizedBox(height: 12),
        FilledButton(onPressed: _addProfile, child: Text(l10n.profileAdd)),
        const SizedBox(height: 12),
        for (final profile in _profiles)
          Card(
            child: ListTile(
              title: Text(profile.name),
              subtitle: Text(
                profile.id == _activeId
                    ? l10n.profileActive
                    : (profile.summary.isEmpty ? profile.id : profile.summary),
              ),
              trailing: Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  FilledButton.tonal(
                    onPressed: () => _selectProfile(profile),
                    child: Text(
                      profile.id == _activeId
                          ? l10n.profileActive
                          : l10n.profileSelect,
                    ),
                  ),
                  const SizedBox(width: 4),
                  IconButton(
                    tooltip: l10n.profileEdit,
                    onPressed: () => _openEdit(profile),
                    icon: const Icon(Icons.edit_outlined),
                  ),
                ],
              ),
            ),
          ),
      ],
    );
  }

  Widget _profileEditBody(
    AppLocalizations l10n,
    TunnelProfile editing,
    bool running,
  ) {
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        Text(
          '${l10n.profileTunnelFor} ${editing.name}',
          style: Theme.of(context).textTheme.titleMedium,
        ),
        const SizedBox(height: 12),
        TextField(
          controller: _rename,
          decoration: InputDecoration(
            labelText: l10n.profileRename,
            border: const OutlineInputBorder(),
          ),
        ),
        const SizedBox(height: 8),
        Wrap(
          spacing: 8,
          children: [
            FilledButton.tonal(
              onPressed: _renameEditing,
              child: Text(l10n.profileSave),
            ),
            if (_profiles.length > 1)
              TextButton(
                onPressed: _deleteEditing,
                child: Text(l10n.profileDelete),
              ),
          ],
        ),
        const SizedBox(height: 16),
        SegmentedButton<int>(
          segments: [
            ButtonSegment(value: 0, label: Text(l10n.navProxy)),
            ButtonSegment(value: 1, label: Text(l10n.navRules)),
            ButtonSegment(value: 2, label: Text(l10n.navBypass)),
          ],
          selected: {_editTab},
          onSelectionChanged: (value) => setState(() => _editTab = value.first),
        ),
        const SizedBox(height: 16),
        if (_editTab == 0) ..._proxyEdit(l10n, editing, running),
        if (_editTab == 1) ..._rulesEdit(l10n),
        if (_editTab == 2) ..._bypassEdit(l10n, editing),
      ],
    );
  }

  List<Widget> _proxyEdit(
    AppLocalizations l10n,
    TunnelProfile editing,
    bool running,
  ) {
    const types = [
      ('socks5', 'SOCKS5'),
      ('http', 'HTTP'),
      ('shadowsocks', 'Shadowsocks'),
      ('vmess', 'VMess'),
      ('vless', 'VLESS'),
      ('trojan', 'Trojan'),
      ('wireguard', 'WireGuard'),
    ];
    return [
      Text(tunnel.lastMessage, style: const TextStyle(fontFamily: 'monospace')),
      if (editing.summary.isNotEmpty) ...[
        const SizedBox(height: 8),
        Text(editing.summary),
      ],
      const SizedBox(height: 12),
      SwitchListTile(
        contentPadding: EdgeInsets.zero,
        title: Text(l10n.profileAllTraffic),
        value: editing.proxyAllTraffic,
        onChanged: (value) async {
          setState(() => editing.proxyAllTraffic = value);
          await _persist();
        },
      ),
      const SizedBox(height: 8),
      const Text('Choose a proxy type, then enter its connection details.'),
      const SizedBox(height: 8),
      Wrap(
        spacing: 8,
        runSpacing: 8,
        children: [
          for (final item in types)
            OutlinedButton(
              onPressed: () => _openEditor(item.$1),
              child: Text(item.$2),
            ),
        ],
      ),
      const SizedBox(height: 16),
      TextField(
        controller: _paste,
        maxLines: 6,
        decoration: InputDecoration(
          border: const OutlineInputBorder(),
          hintText: l10n.hintPaste,
        ),
        onChanged: (_) => _savePasteToEditing(),
      ),
      const SizedBox(height: 12),
      Wrap(
        spacing: 8,
        children: [
          FilledButton(
            onPressed: running
                ? null
                : () async {
                    await _savePasteToEditing();
                    var text = _paste.text.trim();
                    if (text.isEmpty) {
                      text = editing.link;
                    }
                    if (text.isEmpty) {
                      text = (await Clipboard.getData(Clipboard.kTextPlain))
                              ?.text
                              ?.trim() ??
                          '';
                    }
                    await tunnel.start(
                      text,
                      bypassHosts: List<String>.from(editing.bypassHosts),
                    );
                    setState(() {});
                  },
            child: Text(l10n.actionStart),
          ),
          OutlinedButton(
            onPressed: !running
                ? null
                : () async {
                    await tunnel.stop();
                    setState(() {});
                  },
            child: Text(l10n.actionStop),
          ),
          TextButton(
            onPressed: () async {
              final data = await Clipboard.getData(Clipboard.kTextPlain);
              if (data?.text != null) {
                _paste.text = data!.text!;
                await _savePasteToEditing();
                setState(() {});
              }
            },
            child: Text(l10n.actionPaste),
          ),
        ],
      ),
    ];
  }

  List<Widget> _rulesEdit(AppLocalizations l10n) {
    return [
      Text(l10n.navRules, style: Theme.of(context).textTheme.titleSmall),
      const SizedBox(height: 8),
      Text(l10n.rulesMobileHint),
    ];
  }

  List<Widget> _bypassEdit(AppLocalizations l10n, TunnelProfile editing) {
    return [
      Text(l10n.navBypass, style: Theme.of(context).textTheme.titleSmall),
      const SizedBox(height: 8),
      Text(l10n.bypassHint),
      const SizedBox(height: 12),
      for (final host in editing.bypassHosts)
        ListTile(
          contentPadding: EdgeInsets.zero,
          title: Text(host, style: const TextStyle(fontFamily: 'monospace')),
          trailing: IconButton(
            icon: const Icon(Icons.delete_outline),
            onPressed: () async {
              setState(() {
                editing.bypassHosts =
                    editing.bypassHosts.where((h) => h != host).toList();
              });
              await _persist();
            },
          ),
        ),
      TextField(
        controller: _bypass,
        decoration: InputDecoration(
          border: const OutlineInputBorder(),
          hintText: 'example.com or 10.0.0.0/8',
          labelText: l10n.bypassAdd,
        ),
      ),
      const SizedBox(height: 8),
      FilledButton.tonal(
        onPressed: _addBypassHost,
        child: Text(l10n.bypassAdd),
      ),
    ];
  }

  Widget _settingsTab(AppLocalizations l10n) {
    final platform = MediaQuery.platformBrightnessOf(context);
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        Text(l10n.navSettings, style: Theme.of(context).textTheme.titleMedium),
        const SizedBox(height: 12),
        Text('System theme: ${platform == Brightness.light ? 'light' : 'dark'}'),
        const SizedBox(height: 8),
        SegmentedButton<String>(
          segments: const [
            ButtonSegment(value: 'system', label: Text('System')),
            ButtonSegment(value: 'light', label: Text('Light')),
            ButtonSegment(value: 'dark', label: Text('Dark')),
          ],
          selected: {_themeChoice},
          onSelectionChanged: (value) => _setTheme(value.first),
        ),
      ],
    );
  }
}

extension _FirstOrNull<E> on List<E> {
  E? get firstOrNull => isEmpty ? null : first;
}

class _ProxyDialog extends StatefulWidget {
  const _ProxyDialog({required this.type});
  final String type;

  @override
  State<_ProxyDialog> createState() => _ProxyDialogState();
}

class _ProxyDialogState extends State<_ProxyDialog> {
  final host = TextEditingController();
  final port = TextEditingController(text: '443');
  final username = TextEditingController();
  final password = TextEditingController();
  final method = TextEditingController(text: 'aes-256-gcm');
  final uuid = TextEditingController();
  final sni = TextEditingController();
  final privateKey = TextEditingController();
  final publicKey = TextEditingController();
  final localAddress = TextEditingController(text: '10.0.0.2/32');

  @override
  void initState() {
    super.initState();
    port.text = switch (widget.type) {
      'socks5' => '1080',
      'http' => '8080',
      'wireguard' => '51820',
      'shadowsocks' => '8388',
      _ => '443',
    };
  }

  @override
  void dispose() {
    host.dispose();
    port.dispose();
    username.dispose();
    password.dispose();
    method.dispose();
    uuid.dispose();
    sni.dispose();
    privateKey.dispose();
    publicKey.dispose();
    localAddress.dispose();
    super.dispose();
  }

  String _encodeUser(String value) => Uri.encodeComponent(value);

  String buildLink() {
    final h = host.text.trim();
    final p = port.text.trim();
    switch (widget.type) {
      case 'socks5':
        final auth = username.text.isEmpty
            ? ''
            : '${_encodeUser(username.text)}:${_encodeUser(password.text)}@';
        return 'socks5://$auth$h:$p';
      case 'http':
        final auth = username.text.isEmpty
            ? ''
            : '${_encodeUser(username.text)}:${_encodeUser(password.text)}@';
        return 'http://$auth$h:$p';
      case 'shadowsocks':
        final creds = base64.encode(utf8.encode('${method.text}:${password.text}'));
        return 'ss://$creds@$h:$p';
      case 'trojan':
        final query = sni.text.trim().isEmpty ? '' : '?sni=${_encodeUser(sni.text.trim())}';
        return 'trojan://${_encodeUser(password.text)}@$h:$p$query';
      case 'vless':
        final query = sni.text.trim().isEmpty
            ? 'security=tls'
            : 'security=tls&sni=${_encodeUser(sni.text.trim())}';
        return 'vless://${_encodeUser(uuid.text)}@$h:$p?$query';
      case 'vmess':
        final payload = {
          'add': h,
          'port': p,
          'id': uuid.text.trim(),
          'aid': '0',
          'scy': 'auto',
          'net': 'tcp',
          'tls': 'tls',
          'sni': sni.text.trim(),
        };
        return 'vmess://${base64.encode(utf8.encode(jsonEncode(payload)))}';
      case 'wireguard':
        return '''
[Interface]
PrivateKey = ${privateKey.text.trim()}
Address = ${localAddress.text.trim()}

[Peer]
PublicKey = ${publicKey.text.trim()}
Endpoint = $h:$p
AllowedIPs = 0.0.0.0/0, ::/0
''';
      default:
        return '';
    }
  }

  @override
  Widget build(BuildContext context) {
    return AlertDialog(
      title: Text('${widget.type} connection'),
      content: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            TextField(
              controller: host,
              decoration: const InputDecoration(labelText: 'Host or IP'),
            ),
            TextField(
              controller: port,
              keyboardType: TextInputType.number,
              decoration: const InputDecoration(labelText: 'Port'),
            ),
            if (widget.type == 'socks5' || widget.type == 'http') ...[
              TextField(
                controller: username,
                decoration: const InputDecoration(labelText: 'Username'),
              ),
              TextField(
                controller: password,
                obscureText: true,
                decoration: const InputDecoration(labelText: 'Password'),
              ),
            ],
            if (widget.type == 'shadowsocks' || widget.type == 'trojan')
              TextField(
                controller: password,
                obscureText: true,
                decoration: const InputDecoration(labelText: 'Password'),
              ),
            if (widget.type == 'shadowsocks')
              TextField(
                controller: method,
                decoration: const InputDecoration(labelText: 'Method'),
              ),
            if (widget.type == 'vmess' || widget.type == 'vless')
              TextField(
                controller: uuid,
                decoration: const InputDecoration(labelText: 'UUID'),
              ),
            if (widget.type == 'trojan' ||
                widget.type == 'vmess' ||
                widget.type == 'vless')
              TextField(
                controller: sni,
                decoration: const InputDecoration(labelText: 'SNI'),
              ),
            if (widget.type == 'wireguard') ...[
              TextField(
                controller: privateKey,
                decoration: const InputDecoration(labelText: 'Private key'),
              ),
              TextField(
                controller: publicKey,
                decoration: const InputDecoration(labelText: 'Public key'),
              ),
              TextField(
                controller: localAddress,
                decoration: const InputDecoration(labelText: 'Local address'),
              ),
            ],
          ],
        ),
      ),
      actions: [
        TextButton(
          onPressed: () => Navigator.pop(context),
          child: const Text('Cancel'),
        ),
        FilledButton(
          onPressed: () => Navigator.pop(context, buildLink()),
          child: const Text('Save'),
        ),
      ],
    );
  }
}
