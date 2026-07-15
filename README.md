# fmatschSecureMailbox

Kleine Windows-App, die eine ausgewählte Outlook-Datendatei (.ost) automatisch in ein
Zielverzeichnis sichert – sobald die Datei nicht in Verwendung ist, spätestens beim
Herunterfahren. Das Herunterfahren wird dabei verzögert, bis die Kopie abgeschlossen ist.
Im Ziel wird eine vorhandene Datei überschrieben.

## Download

Fertige EXE (keine Installation nötig):
**[fmatschSecureMailbox.exe herunterladen](https://github.com/fmatsch/fmatschSecureMailbox/releases/latest/download/fmatschSecureMailbox.exe)**
(alle Versionen unter [Releases](https://github.com/fmatsch/fmatschSecureMailbox/releases))

## Verwendung

1. `bin\fmatschSecureMailbox.exe` starten.
2. OST-Datei über **Durchsuchen…** auswählen (Standardordner:
   `%LOCALAPPDATA%\Microsoft\Outlook`) – oder **OST-Dateien automatisch suchen…**
   klicken: Die App durchsucht dann das Windows-Laufwerk nach allen .ost-Dateien
   (Standard-Outlook-Ordner zuerst, Treffer erscheinen sofort) und übernimmt die
   ausgewählte Datei per Doppelklick.
3. Zielverzeichnis über **Auswählen…** festlegen.
4. Haken bei **Mit Windows starten** setzen – die App startet dann künftig
   automatisch minimiert im Infobereich (neben der Uhr).

Das war's. Die App prüft alle 2 Minuten, ob sich die OST-Datei geändert hat und ob sie
frei ist (Outlook geschlossen), und sichert dann automatisch. Beim Herunterfahren oder
Abmelden wartet sie, bis Outlook die Datei freigegeben hat, kopiert sie und lässt
Windows erst danach weiter herunterfahren (Windows zeigt dabei den Hinweis
„Die Outlook-Datendatei wird gesichert").

- **Jetzt sichern**: manuelle Sicherung; läuft Outlook, bietet die App an, es zu schließen.
- **X (Schließen)** minimiert nur in den Infobereich; Beenden über das Tray-Menü.
- **Protokoll anzeigen** (Tray-Menü) öffnet das Sicherungsprotokoll.

## Technische Details

- .NET Framework 4.x WinForms – läuft ohne Zusatzinstallation auf Windows 10/11.
- Einstellungen und Protokoll: `%APPDATA%\fmatschSecureMailbox\`
- Autostart: Registrierungsschlüssel `HKCU\...\CurrentVersion\Run` (nur bei gesetztem Haken).
- Shutdown-Ablauf: Die App meldet sich mit niedriger Shutdown-Priorität an
  (`SetProcessShutdownParameters`), wird also erst nach Outlook benachrichtigt.
  Bei `WM_QUERYENDSESSION` setzt sie einen Blockierungsgrund
  (`ShutdownBlockReasonCreate`), bei `WM_ENDSESSION` wartet sie bis zu 120 s auf die
  Freigabe der Datei, kopiert sie (erst als `.tmp`, dann Umbenennen – im Ziel liegt nie
  eine halbe Sicherung) und gibt das Herunterfahren danach frei.
- Gesichert wird nur, wenn sich die Datei seit der letzten Sicherung geändert hat.

## Neu bauen

```
build.cmd
```

Verwendet den in Windows enthaltenen C#-Compiler
(`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`); kein SDK nötig.
Ergebnis: `bin\fmatschSecureMailbox.exe`.
