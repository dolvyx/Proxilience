# Proxilience

Умный HTTP/SOCKS5 прокси для Windows (TUN). Весь трафик или правила по exe/папкам.

## Файлы в корне

| Файл | Назначение |
|------|------------|
| `Proxilience.exe` | Приложение |
| `Proxilience.Setup.exe` | Мастер установки |
| `build.ps1` | Сборка обоих exe в корень |

## Сборка

```powershell
.\build.ps1
```

## Установка

Запусти `Proxilience.Setup.exe` (рядом должен лежать `Proxilience.exe`) → выбери папку → Готово.

Или сразу `Proxilience.exe` (нужен .NET 8 Desktop Runtime и права админа для TUN).
