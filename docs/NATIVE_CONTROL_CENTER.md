# NexShell Control Center

**30. Dezember 2026 · lokal nach 0.36.12.** Die Übersicht liest nur den Namen der gebundenen Audioausgabe. Die Detailseite benötigt weiterhin alle Geräte. Bei verschwundenem Endpunkt bleibt die Beschriftung bis zur nächsten Bindung leer. Die vollständige Aufzählung zur Ermittlung eines Namens entfällt. Ein Zeitgewinn beim Öffnen ist aus den bisherigen Menüfilmen nicht sicher abzuleiten. Bei fehlendem Namen die Ausgabe mit der Detailseite vergleichen.

## Bluetooth öffnen · 29. Dezember 2026 · lokal nach 0.36.12

Die Ladezeile gab bisher die erste Zielhöhe vor. Die Höhe der Übersicht bleibt jetzt bis zur gemessenen Geräteliste die Untergrenze innerhalb des verfügbaren Platzes. Geräte und Navigation erscheinen sofort, auch wenn Windows langsam antwortet. Eine kurze fertige Liste darf die Fläche weiterhin verkleinern. Die Übersicht und eine zurückliegende Seite teilen keine offenen Ladevorgänge. Bei Änderungen am Seitenwechsel auch schnelle Rücknavigation prüfen.

Die Abfragen für klassische und LE-Geräte laufen gleichzeitig. Bei doppelten Einträgen gilt weiter die bisherige Reihenfolge. Meldungen der Verbindungsbeobachter vor demselben Zeichenauftrag bauen die Liste nur einmal auf. Größenmeldungen lösen zusammen eine Messung nach dem Layout aus. Bei Fehlern auf einzelnen Adaptern die parallele Abfrage getrennt von der Höhenkorrektur überprüfen. [Messwerte](PERFORMANCE_AUDIT.md)

**29. Dezember 2026 · 0.36.11.** Die Übersicht liest nur die Anzahl der Anzeigen. Namen und Gerätekennungen ermittelt erst die Detailansicht. WLAN-Verbindungsabfrage und Beobachtung verbundener Bluetooth-Geräte starten nach dem Layout mit niedriger Dispatcher-Priorität. Beim schnellen Verlassen verhindert das Seitentoken den verspäteten Start. Bei ausbleibenden Meldungen den Startzeitpunkt prüfen. Nur bestätigte Zustände werden angezeigt.

**26. Dezember 2026 · für 0.23.0, Bens Vorgabe.** Die einzelnen Glasstücke wirkten wie „Boxen, die so random rumschweben“. Alle Bausteine liegen jetzt auf einem gemeinsamen Glas-Panel (Radius 28, Innenabstand 12, Bausteine mit Radius 16 als hellere Felder). Das gilt am Dock und unter der Menüleiste.

- Eine Seite öffnet sich im selben Panel: Die Höhe gleitet, der Inhalt blendet über. Die Kante am Dock oder an der Leiste bleibt stehen.
- Während der Bewegung trägt ein geschlossener Körper die Form, weil Live-Glas WPF einige Bilder später folgt.
- Alternative war das schwebende Raster aus 0.22.0. Neu bewerten nur auf Bens Wunsch.

Der folgende Abschnitt beschreibt den Stand 0.22.0. Einzelne Glasstücke und das Wachsen eines Bausteins sind damit abgelöst.

**26. Dezember 2026 · für 0.22.0, von Ben freigegeben mit „jaja mach das ALLES“.** Auslöser: Die Schnellsteuerung sah „noch richtig billig“ aus. Der große Kasten ist weg. Jeder Baustein ist ein eigenes Glasstück im selben Dock-Fenster, dazwischen ist der Desktop zu sehen und klickbar. Fokus und Musik sind neu. Kurze Namen stehen unter den Symbolen, der volle Name in Tooltip und Vorlesename.

- Ein Baustein wächst an Ort und Stelle zu seiner Seite und schrumpft beim Zurückgehen wieder. Das Fenster behält dabei seine Größe.
- Live-Glas folgt WPF einige Bilder später. Während der Bewegung trägt deshalb ein geschlossener Körper die Form, ruhende Bausteine behalten ihr Glas. Am Ziel wird der Körper wieder zu Glas.
- Eine Seite ist eine Fläche mit Zeilen, ohne Kästen darin.
- Die NexShell-Einstellungen liegen unter „Mehr“.
- Helligkeit erscheint weiter nur, wenn der Bildschirm sie meldet. Die beiden externen Monitore am Testrechner melden sie nicht.
- Prüfung: `--desktop-controls [Ordner]` verfolgt Öffnen und Schließen Bild für Bild. Lokal Median 14 ms, 95 % unter 41 ms.

**25. Dezember 2026 · Branch `design/liquid-glass`.** Die Startseite ist 420 breit und folgt in der Höhe dem Inhalt. WLAN und Bluetooth haben runde Schalter mit Zustand und eigenem Detailweg, Lautstärke und Helligkeit eine große Reglerkapsel. Detailseiten verwenden gruppierte Zeilen. Das Lesen der Helligkeit bricht ohne WMI-Ergebnis nicht mehr ab. Nicht auf Hardware gesehen: WLAN-Netzliste, aktiver Helligkeitsregler, Akkuanzeige, Windows-Kontrast. [Gestaltungsvorgabe](LIQUID_GLASS_DESIGN.md)

0.13.0 verwendet gemeinsame Panel-Innenabstände, größere Detailzeilen und eine Bluetooth-Geräteliste mit bestätigten Statusangaben. Hauptkacheln und Windows-Übergaben behalten ihre bisherige Bedienung. [Produktabnahme](PRODUCT_ACCEPTANCE_0.13.0.md)

0.12.1 hält die gewählte Kontrastpolarität für Überschriften, sekundäre Texte, Icons und Regler. Bestätigte eingeschaltete Funkkacheln nutzen den vom System gemeldeten Akzent. [Theme-Prüfungen](PRODUCT_ACCEPTANCE_0.12.1.md#lesbarkeit-und-material)

0.11.0 ersetzt den nahezu deckenden Panelgrund durch adaptives Glas und verwendet transparente Kacheln. Textaktionen bleiben bei Hover in ihrer Größe stabil. Detailseiten wechseln per kurzer Überblendung. [Produktabnahme](PRODUCT_ACCEPTANCE_0.11.0.md)

0.10.9 verwendet bestätigte Schalter für WLAN, Bluetooth und unterstützte Bedienungshilfen. Bluetooth gruppiert verbundene und gekoppelte Geräte. Die Audioseite zeigt den vom System bestätigten Standardausgang. [Detaildesign und Grenzen](VISUAL_QUALITY_AUDIT_0.10.9.md#control-center)

Stand 4. Dezember 2026 · 0.10.8 Beta. Rechts im Dock öffnet das Reglersymbol eine Windows-inspirierte Schnellsteuerung im bestehenden Dock-HWND. Raster, geteilte Funkaktionen, Audioleiste und Rücknavigation folgen dem Windows-Bedienmuster. Proportionen, Beschriftungen, Grafik und Farben gehören zum NexShell-Design. Die eigene dichte Paneloberfläche hält lange Geräte- und Netzwerknamen lesbar. Escape, Außenklick und Rücknavigation bleiben erreichbar.

| Funktion | Quelle und Integration | Praktische Grenzen |
| --- | --- | --- |
| WLAN-Funk | WinRT `Radio` liest den Zustand und setzt ihn bei genau einem geeigneten Adapter nach Nutzeraktion. `StateChanged` und Readback bestätigen die Änderung. | Gerät, Richtlinie und Windows-Zugriff können die Aktion sperren. |
| WLAN-Netze | Dokumentiertes Native Wi-Fi liest sichtbare Netze, Signal, Schutz und Verbindungsstatus. Expliziter Scan. Verbinden ruft ein vorhandenes Windows-Profil auf. Trennen nutzt den betreffenden Adapter. | Standortzustimmung kann erforderlich sein. Es gibt keine eigene Passwortmaske und kein Nachbilden einer Neukonfiguration. Die Scannergebnisse sind auf 48 Einträge begrenzt. [Native Wi-Fi](https://learn.microsoft.com/en-us/windows/win32/api/_nwifi/) · [Standortzugriff](https://learn.microsoft.com/en-us/windows/win32/nativewifi/wi-fi-access-location-changes) |
| Bluetooth | WinRT Radio steuert das Funkmodul nach Zustimmung. Windows-DeviceWatcher meldet echte Verbindungen. `DeviceInformation` liest bekannte klassische und LE-Geräte per Aktion. | Gerätespezifische Profile, Kopplung, Trennen einzelner Geräte und Batterie bleiben in Windows, solange echte Hardware und ein allgemeiner belastbarer Steuerpfad fehlen. [Microsoft BluetoothDevice](https://learn.microsoft.com/en-us/uwp/api/windows.devices.bluetooth.bluetoothdevice) · [Radio](https://learn.microsoft.com/en-us/uwp/api/windows.devices.radios.radio) |
| Lautstärke und Stumm | Ein gemeinsam genutzter, ereignisbasierter Core-Audio-Ausgabeadapter versorgt Island und Dock. | Die Steuerung betrifft den Standardausgang der Rolle Multimedia. |
| Audio-Ausgänge | `IMMDeviceEnumerator` listet aktive Endpunkte. Property Store liefert echte Gerätenamen. Das Standardgerät trägt eine eigene Markierung. | Die öffentliche Auflistungs-API setzt kein systemweites Standardgerät. Auswahl und App-Mixer laufen über Windows. [Core Audio](https://learn.microsoft.com/en-us/windows/win32/coreaudio/device-properties) |
| Helligkeit | Interne Displays nutzen die vorhandene WMI-Schnittstelle. Ein einzelner eindeutig zugeordneter externer DDC/CI-Monitor nutzt DXVA2 mit vorheriger Capability-Abfrage. Die Detailseite bietet eine Monitorwahl. | Ohne unterstützte Hardware gibt es keinen Regler. Der nativen Zuweisung folgt eine lesende Bestätigung. [Monitor-APIs](https://learn.microsoft.com/en-us/windows/win32/monitor/monitor-configuration-functions) |
| Akku und Energie | Windows liefert Akkuwert und Ladezustand, falls vorhanden. `PowerManager` liefert den aktuellen Energiesparstatus. | Systeme ohne passenden Status zeigen nur die Windows-Aktion. Direkte Energiesparumschaltung ist in diesem Build nicht implementiert. [PowerManager](https://learn.microsoft.com/en-us/uwp/api/windows.system.power.powermanager) |
| Barrierefreiheit | `SystemParametersInfo` liest und setzt ausschließlich das jeweilige Ein-/Aus-Bit für Einrastfunktion und Umschalttasten auf Klick. | Windows verwaltet Lupe, Mono-Audio, Narrator, Farbfilter und Untertitel einschließlich Sprachdateien und Zustimmungen. [Win32-Barrierefreiheit](https://learn.microsoft.com/en-us/windows/win32/winauto/built-in-accessibility-features) |
| Flugzeugmodus und Nachtmodus | Seit 0.30.2 öffnet die Kachel direkt die Windows-Einstellung. Die frühere Zwischenseite enthielt nur diesen Link. | Kein gleichwertiger öffentlicher allgemeiner Schalter wurde im aktuellen Win32-Setup verifiziert. |
| VPN, Hotspot, Projektion | Offizielle Windows-Einstellungsseiten, soweit vom Gerät bereitgestellt. | RAS deckt Windows-RAS-Profile ab. Hotspot- und Projektionsfähigkeiten hängen von Gerätezugriff und Berechtigung ab. Diese Version besitzt dafür keine generischen Ein-/Aus-Schalter. [RAS](https://learn.microsoft.com/en-us/windows/win32/rras/virtual-private-network-connections) · [Offizielle Windows-Einstellungsseiten](https://learn.microsoft.com/en-us/windows/apps/develop/launch/launch-settings) |

Ein Detaillink und ein direkt wirkender Funk-Schalter haben getrennte Klickflächen. Statusfarben werden aus bestätigten Daten abgeleitet. Unbekannte Zustände bleiben erkennbar. Keine Funkaktion startet von allein. Darstellung und Spezialdienste enden bei Fensterverlust oder Schließen. Netzwerknamen, Gerätenamen, Funkkennungen und Profile werden nur für die sichtbare Sitzung verarbeitet und weder protokolliert noch gespeichert. Weitere native Aktionen werden nach dokumentiertem Zugriff und Test auf einem separaten betroffenen Gerät ergänzt. [Sicherheit](SECURITY.md) · [Prüfprotokoll](TESTING.md)
