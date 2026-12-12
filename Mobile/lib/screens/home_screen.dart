import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../l10n/app_localizations.dart';
import '../main.dart';
import '../services/tunnel_channel.dart';

class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key});

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  final _paste = TextEditingController();
  int _tab = 0;
  String _themeChoice = 'system';
  String _summary = '';

  TunnelChannel get tunnel => TunnelChannel.instance;

  Future<void> _refresh() async {
    await tunnel.init();
    final prefs = await SharedPreferences.getInstance();
    _themeChoice = prefs.getString('uiTheme') ?? 'system';
    _summary = prefs.getString('proxySummary') ?? '';
    if (mounted) setState(() {});
  }

  @override
  void initState() {
    super.initState();
    _refresh();
  }

  @override
  void dispose() {
    _paste.dispose();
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

  Future<void> _openEditor(String type) async {
    final link = await showDialog<String>(
      context: context,
      builder: (context) => _ProxyDialog(type: type),
    );
    if (link == null || link.isEmpty) return;
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString('proxyLink', link);
    await prefs.setString('proxySummary', type);
    _paste.text = link;
    setState(() => _summary = type);
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final running = tunnel.running;

    return Scaffold(
      appBar: AppBar(
        title: Text('${l10n.appTitle} · 4.1.0'),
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
          _proxyTab(l10n, running),
          _rulesTab(l10n),
          _settingsTab(l10n),
        ],
      ),
      bottomNavigationBar: NavigationBar(
        selectedIndex: _tab,
        onDestinationSelected: (i) => setState(() => _tab = i),
        destinations: [
          NavigationDestination(
            icon: const Icon(Icons.lan_outlined),
            label: l10n.navProxy,
          ),
          NavigationDestination(
            icon: const Icon(Icons.rule_folder_outlined),
            label: l10n.navRules,
          ),
          NavigationDestination(
            icon: const Icon(Icons.settings_outlined),
            label: l10n.navSettings,
          ),
        ],
      ),
    );
  }

  Widget _proxyTab(AppLocalizations l10n, bool running) {
    const types = [
      ('socks5', 'SOCKS5'),
      ('http', 'HTTP'),
      ('shadowsocks', 'Shadowsocks'),
      ('vmess', 'VMess'),
      ('vless', 'VLESS'),
      ('trojan', 'Trojan'),
      ('wireguard', 'WireGuard'),
    ];
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        Text(l10n.statusStub, style: Theme.of(context).textTheme.titleMedium),
        const SizedBox(height: 8),
        Text(tunnel.lastMessage, style: const TextStyle(fontFamily: 'monospace')),
        if (_summary.isNotEmpty) ...[
          const SizedBox(height: 8),
          Text(_summary),
        ],
        const SizedBox(height: 16),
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
        ),
        const SizedBox(height: 12),
        Wrap(
          spacing: 8,
          children: [
            FilledButton(
              onPressed: running
                  ? null
                  : () async {
                      var text = _paste.text.trim();
                      if (text.isEmpty) {
                        final prefs = await SharedPreferences.getInstance();
                        text = prefs.getString('proxyLink') ?? '';
                      }
                      if (text.isEmpty) {
                        text = (await Clipboard.getData(Clipboard.kTextPlain))
                                ?.text
                                ?.trim() ??
                            '';
                      }
                      await tunnel.start(text);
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
                  setState(() {});
                }
              },
              child: Text(l10n.actionPaste),
            ),
          ],
        ),
      ],
    );
  }

  Widget _rulesTab(AppLocalizations l10n) {
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        Text(l10n.navRules, style: Theme.of(context).textTheme.titleMedium),
        const SizedBox(height: 8),
        const Text(
          'Android and iOS route the device tunnel. Program and folder picks are available on the desktop app.',
        ),
      ],
    );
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
