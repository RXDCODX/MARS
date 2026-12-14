# 08. Захват и расшифровка трафика

## Рабочая схема: Npcap + `SSLKEYLOGFILE` ✅

Игра (UE/Polaris) пишет TLS-ключи в файл из `SSLKEYLOGFILE`; без него HTTP/2 не расшифровать
(`http2_without_keylog = 0`, `http2_with_keylog = 1860` в эталонной сессии).

```powershell
# 1. Закрыть Steam (иначе переменная не дойдёт до процессов Steam), затем:
$env:SSLKEYLOGFILE = "C:\path\sslkeys.log"
# 2. Запустить Steam из этого же окружения
Start-Process "C:\program files (x86)\steam\steam.exe"
# 3. Запустить игру
Start-Process "steam://rungameid/1778820"
# 4. Параллельно снять трафик tshark (лучше активный интерфейс)
tshark -i 3 -w capture.pcapng -n
```

Проверено 14.12.2026:

- прямой запуск `TEKKEN 8.exe` завершается с кодом **53** — игра стартует только через Steam;
- `SSLKEYLOGFILE`, выставленный после запуска Steam, до игры не доходит — нужен перезапуск Steam;
- keylog вырос до ~182 КБ, HTTP/2 расшифровался.

ETW-вариант (`etwdump.exe`, провайдеры NDIS/Winsock/Schannel) даёт пакеты и live-снимки TCP/UDP/DNS,
но **не даёт TLS-ключей** — для HTTP/2 полезен только как дополнение.

## Полезные команды

```powershell
# список запросов
tshark -r capture.pcapng -o tls.keylog_file:sslkeys.log -Y "http2.headers.method" `
  -T fields -e http2.headers.authority -e http2.headers.path

# проверка расшифровки
tshark -r capture.pcapng -o tls.keylog_file:sslkeys.log -Y http2 -T fields -e frame.number | Measure-Object
```

Дальше тела декодируются MessagePack-декодером (`01-protocol.md`) и из них достаётся JSON-строка.

## Грабли захвата

1. **TLS 1.3 без keylog не расшифровать** — вся польза только от `sslkeys.log`.
2. **Пустой `sslkeys.log`** (сессия `20260313_181806`, 0 байт) — переменная не дошла до игры.
   Проверяйте размер лога сразу после старта.
3. **Слишком короткий capture** (сессия `20260313_181003`: ключи 49 КБ, PCAP 9.7 КБ) — почти ничего не поймано.
4. **Убийство `tshark` через `Stop-Process` обрезает pcapng.** В сессии `20260313_181920` `capture.pcapng`
   нечитаем («cut short in the middle of a packet»); рабочий файл — `capture_fixed.pcapng`. Останавливайте захват
   штатно (Ctrl+C / корректный сигнал).
5. **Захват на всех интерфейсах даёт шум** (Twitch, NVIDIA, браузер) и **потерю пакетов** на больших ответах.
   Снимайте активный интерфейс. На машине исследования игровой трафик шёл через AmneziaVPN (NPF index 4),
   а после отключения VPN — через Ethernet (NPF index 3).
   Пример потери: ответ `2600` заявлял JSON 780 281 байт, в PCAP попало 202 566 байт.
6. **`http2.data.data` может отдавать несколько значений на кадр**, включая всё реассебмблированное тело
   в последнем кадре. Склейка всех HEX-токенов подряд удваивает тело. Правило: если среди токенов есть один
   длиной ≈ сумме `http2.length` потока — берите его, иначе конкатенируйте сырые сегменты и проверяйте длину
   по заголовку MessagePack (`str16`/`str32`).
7. **Интерфейсы в `tshark -D` нумеруются отдельно от ifIndex Windows**: NPF index ≠ ifIndex адаптера.
   Сверяйте имя адаптера (Ethernet, AmneziaVPN и т.п.).
8. **Папка `captures/` не гарантирует Tekken**: сессия `20260406_103347` снимала `GGST-Win64-Shipping`
   (Guilty Gear Strive).
9. **Сохраняйте rolling session**: после каждого ответа сервера токен новый. Если исследовать трафик
   параллельно с живой игрой — её сессия «съедается» (см. `02-authentication.md`).

## Отладочные скрипты-оригиналы

В репозитории `D:\VS\WireMCP`:

- `tekken_decrypt_capture.ps1` — перезапуск Steam + `SSLKEYLOGFILE` + tshark + отчёты;
- `tekken_capture.ps1` — ETW-захват (без ключей);
- `decrypt_captures/tekken_decrypt_capture_20260313_181920/` — эталонная дешифрованная сессия
  (`capture_fixed.pcapng`, `sslkeys.log`, `http2_verbose_backend.txt`, `friend_profile_evidence.txt`);
- `exported_http2/` — ~270 экспортированных объектов HTTP/2;
- `TekkenProfileClient/` — C#-клиент auth/profile/tekkenid.
