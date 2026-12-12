import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../l10n/app_localizations.dart';
import '../services/tunnel_channel.dart';

class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key});

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  final _paste = TextEditingController();
  int _tab = 0;

  TunnelChannel get tunnel => TunnelChannel.instance;

  Future<void> _refresh() async {
    await tunnel.init();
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

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final running = tunnel.running;

    return Scaffold(
      appBar: AppBar(
        title: Text('${l10n.appTitle} · 2.0.0'),
        actions: [
          Padding(
            padding: const EdgeInsets.only(right: 12),
            child: Chip(
              label: Text(running ? l10n.statusRunning : l10n.statusStopped),
              backgroundColor:
                  running ? const Color(0xFF1B3A2F) : const Color(0xFF2A3140),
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
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        Text(l10n.statusStub, style: Theme.of(context).textTheme.titleMedium),
        const SizedBox(height: 8),
        Text(tunnel.lastMessage,
            style: const TextStyle(fontFamily: 'monospace')),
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
          'Process / domain rules will sync from shared schema v2. '
          'Mobile uses OS VPN routing; desktop uses sing-box process rules.',
        ),
      ],
    );
  }

  Widget _settingsTab(AppLocalizations l10n) {
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        Text(l10n.navSettings, style: Theme.of(context).textTheme.titleMedium),
        const SizedBox(height: 12),
        ListTile(
          title: Text(l10n.androidVpnStub),
          subtitle: const Text('android/…/ProxilienceVpnService.kt'),
        ),
        ListTile(
          title: Text(l10n.iosNeStub),
          subtitle: const Text('ios/TunnelExtension/PacketTunnelProvider.swift'),
        ),
      ],
    );
  }
}
