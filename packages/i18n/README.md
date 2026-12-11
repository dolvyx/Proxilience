# Shared i18n

Source of truth for strings remains `tools/gen_loc.py` (and legacy `legacy/windows-wpf/src/Shared/Loc.cs`).

Bridges:

- Desktop: `apps/desktop/src/i18n.ts`
- Mobile: `apps/mobile/lib/l10n` + `apps/mobile/assets/i18n`

Export a JSON snapshot for tooling:

```powershell
python tools/export_i18n_json.py
```
