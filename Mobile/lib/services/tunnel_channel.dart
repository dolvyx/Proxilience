import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';

/// Platform channel for libbox VpnService and the iOS Network Extension.
class TunnelChannel {
  TunnelChannel._();
  static final TunnelChannel instance = TunnelChannel._();

  static const MethodChannel _channel =
      MethodChannel('com.dolvyx.proxilience/tunnel');

  bool running = false;
  String lastMessage = 'idle';

  Future<void> init() async {
    try {
      final status = await _channel.invokeMethod<Map>('status');
      running = status?['running'] == true;
      lastMessage = status?['message']?.toString() ?? lastMessage;
    } on MissingPluginException {
      lastMessage = 'stub (${defaultTargetPlatform.name})';
    } catch (e) {
      lastMessage = e.toString();
    }
  }

  Future<void> start(
    String configText, {
    List<String> bypassHosts = const <String>[],
  }) async {
    try {
      final started = await _channel.invokeMethod<Map>('start', {
        'config': configText,
        'bypassHosts': bypassHosts,
      });
      running = started?['running'] == true;
      lastMessage = started?['message']?.toString() ?? 'started';
      if (!running) {
        await init();
      }
    } on MissingPluginException {
      running = false;
      lastMessage = 'tunnel plugin missing (${defaultTargetPlatform.name})';
    } on PlatformException catch (e) {
      running = false;
      lastMessage = e.message ?? e.code;
    }
  }

  Future<void> stop() async {
    try {
      final stopped = await _channel.invokeMethod<Map>('stop');
      running = stopped?['running'] == true;
      lastMessage = stopped?['message']?.toString() ?? 'stopped';
    } on MissingPluginException {
      running = false;
      lastMessage = 'tunnel plugin missing';
    } on PlatformException catch (e) {
      lastMessage = e.message ?? e.code;
      await init();
    }
  }
}
