import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';

/// Platform channel placeholder for libbox / VpnService / Network Extension.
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

  Future<void> start(String configText) async {
    try {
      await _channel.invokeMethod('start', {'config': configText});
      running = true;
      lastMessage = 'started';
    } on MissingPluginException {
      running = true;
      lastMessage = 'stub start (${defaultTargetPlatform.name})';
    }
  }

  Future<void> stop() async {
    try {
      await _channel.invokeMethod('stop');
      running = false;
      lastMessage = 'stopped';
    } on MissingPluginException {
      running = false;
      lastMessage = 'stub stop';
    }
  }
}
