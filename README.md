# Proxilience

Умный HTTP/SOCKS5 прокси для Windows. Для обычных пользователей — один установщик, без ручной установки .NET и движка.

## Что скачать

| Файл | Для кого |
|------|----------|
| **`Proxilience.Setup.exe`** | Обычная установка (рекомендуется) |
| `Proxilience\` | Portable-папка целиком |
| `Proxilience.exe` | Только вместе с папкой `engine` рядом |

## Установка

1. Запусти `Proxilience.Setup.exe`
2. Выбери папку (по умолчанию `%LocalAppData%\Programs\Proxilience`)
3. Готово — внутри уже есть .NET runtime, sing-box и wintun

При первом **Старте** Windows попросит права администратора (нужно для TUN).

## Сборка

```powershell
.\build.ps1
```

Скрипт собирает self-contained приложение, скачивает движок, упаковывает всё в Setup.
