# Mobile / Android

Android platform project for the shared Flutter app in `Mobile/lib`.

- `ProxilienceVpnService` — VpnService that starts and stops sing-box libbox 1.14.7
- `MainActivity` — MethodChannel `com.dolvyx.proxilience/tunnel`, including the VPN permission prompt

Gradle downloads `libbox.aar` from `https://github.com/singbox-android/libbox/releases/download/1.14.7/libbox.aar` into `app/libs/` and checks SHA-256 `5876e77032dfecbe0f4d5f8ac2781a63dabcbdb9c0c121e0ed01213d55921157`. The AAR is about 114 MB and stays out of git.

Start accepts a sing-box JSON config, an HTTP/HTTPS/SOCKS link, Shadowsocks, Trojan, VLESS, VMess, or a WireGuard `.conf`. libbox opens the TUN through `VpnService.Builder` and protects its own sockets. Stop closes that libbox service only.

Flutter tooling looks for `Mobile/android`. On case-sensitive systems run `Mobile/link-flutter-platforms.sh` so `android` points here. Windows treats `Android` and `android` as the same folder.
