# Arbeit an NexShell

- Lies vor Änderungen `docs/START.md`, `docs/PROJECT_STATUS.md` und die zur Aufgabe gehörenden Fachnotizen. Die Projektunterlagen enthalten die Entscheidungen und den Arbeitsstand für weitere Sitzungen.
- Foundation bis Phase 9 sind auf main gesichert. Phase 10 bereitet die 0.10.0-Beta vor. Beginne weitere Phasen nach ausdrücklicher Freigabe. Eigenständig getroffene technische Entscheidungen müssen begründet, überprüfbar und reversibel sein.
- Pflege die Markdown-Dateien in `docs/` zusammen mit den jeweiligen Projektänderungen. Bei Änderungen an Verhalten, Machbarkeit, Schnittstellen, Risiken oder Meilensteinen aktualisiere die betroffenen Fachnotizen und bei einem geänderten Arbeitsstand `docs/PROJECT_STATUS.md`. Neue dauerhafte Projektnotizen gehören in den Index `docs/START.md`. Verwende relative Markdown-Links und prüfe sie bei Umbenennungen.
- Halte Entscheidungen mit Datum, Status, Gründen, Alternativen und Bedingungen für eine Neubewertung fest. Unterscheide dokumentierte API-Eigenschaften, lokale Beobachtungen und offene Annahmen. Verweise bei Testergebnissen auf Umgebung, Szenario und Ergebnis.
- Bevorzuge projektlokale Werkzeuge. Hole vor systemweiten Installationen und vor irreversiblen, sicherheitskritischen oder weitreichenden Systemänderungen Zustimmung ein.
- Verwende für Windows-Integration dokumentierte APIs, respektiere Rechte- und Fokusgrenzen und stelle Ressourcen bei Modulstopp oder Programmende frei. Halte die Produktgrenzen aus `docs/SECURITY.md` ein.

## Verbindliche Oberflächenregeln

- Das Settings Center priorisiert häufige Aufgaben und zeigt vertiefende Optionen im jeweiligen Kontext. Die Suche führt zum tatsächlichen Steuerelement. Verwende die eigene NexShell-Marke konsistent. Größen- und Fokuswechsel zählen nicht als Zeigerbewegung. Visuelle Abnahme prüft die tatsächliche Anwendung. [Abnahme 0.14.0](docs/PRODUCT_ACCEPTANCE_0.14.0.md)

- **Vereinfachung und Desktop-Verhalten.** Technische Standardwerte brauchen keine regulären Einstellungscontrols. Dock und Start speichern getrennte Pins. Häufige App-Änderungen erhalten feste Dock-Controls und Hover-Lifecycle. Eine pausierte Mediensitzung bleibt verfügbar. Ein Beta-Update kann mit der echten Vorgängerversion ohne UI gegen die veröffentlichten Artefakte geprüft werden. [Abnahme 0.15.0](docs/PRODUCT_ACCEPTANCE_0.15.0.md)

- **Island First und Dock Second.** Priorisiere die Information und gib ihr Platz. Normale Rücknavigation hält die Island über den Größenübergang offen. Ein Modus liefert nachvollziehbare Bedienfunktionen und nimmt temporäre Änderungen bei seinem Ende zurück. Taskleistenänderungen brauchen einen unabhängigen Rückweg. Build-Erfolg und visuelle Produktabnahme bleiben getrennte Nachweise. [Abnahme 0.13.0](docs/PRODUCT_ACCEPTANCE_0.13.0.md)

- Gewöhnliche Mausklicks behalten funktionalen Fokus und erzeugen keine dauerhafte Fokuskontur. Zeige Tastaturfokus separat von Hover, Pressed und aktiver Auswahl. Der Taskleisten-Ersatz ist seit dem 25. Dezember 2026 eine dauerhafte Einstellung für alle Bildschirme. Jede Änderung daran erhält die Rückwege aus [Dock als Windows-Taskleiste](docs/TASKBAR.md). [Abnahme 0.12.2](docs/PRODUCT_ACCEPTANCE_0.12.2.md)

- Halte den gewählten Hell-/Dunkel-Kontrast auch in der Glas-Hülle ein. Bestätigt aktive Controls im Control Center verwenden das NexShell-Blau, auf Wunsch den Windows-Akzent, mit lesbarer Kontrastfarbe. Kleine Start-Aktionen öffnen ein verankertes Flyout in derselben Hülle. App-Startanimationen folgen beobachteten Fenstern, Fehlern und einem endlichen Timeout. [Abnahme 0.12.1](docs/PRODUCT_ACCEPTANCE_0.12.1.md)

- Funktionsqualität und visuelle Qualität haben Vorrang vor künstlichen Speicherzielen. Live-Blur braucht sichtbare Weichzeichnung realer Hintergründe. Alpha-Transparenz und analytische Kantenbeleuchtung sind eigene Verfahren. Optische Brechung braucht messbare geometrische Hintergrundverschiebung. Ein vollständiger Taskleisten-Ersatz braucht tatsächliches Ausblenden, Dock-Sichtbarkeit und einen praktisch geprüften unabhängigen Rückweg. Komponentenprüfungen und Produktabnahme auf dem installierten Desktop werden separat dokumentiert. [Produktabnahme 0.12.0](docs/PRODUCT_ACCEPTANCE_0.12.0.md)

- Produktabnahme prüft den realen Interaktionsweg des installierten Builds. Komponententests bleiben eigene Nachweise. Material folgt der sichtbaren Komposition. Seit dem 28. Dezember 2026 bricht die [Linse](docs/LIQUID_GLASS_RENDERER.md#linse-seit-0340) auf Bens Wunsch die Bilddatei des Hintergrunds, abschaltbar in den Einstellungen. Textzeilen behalten ihre Geometrie bei Eingaben. Systemweite Taskleistenänderungen brauchen einen erfolgreich geprüften, unabhängigen Rückweg. [Abnahme 0.11.0](docs/PRODUCT_ACCEPTANCE_0.11.0.md)

- Minimalistische Interaktion braucht sichtbares Hover-, Druck-, Fokus- und Auswahlsignal an der betätigten Funktion. Optische Prototypen werden zusätzlich in der installierbaren Anwendung über echten Fenstern geprüft. DWM-Vorschauen bleiben passive Dock-Flächen. [Audit 0.10.9](docs/VISUAL_QUALITY_AUDIT_0.10.9.md)

- Die allgemeine Oberfläche verwendet freie Aktionen und Apple-inspirierte Bewegung. Das Control Center im Dock übernimmt Windows-Schnellsteuerungslogik als eigene, zusammenhängende NexShell-Oberfläche. Nur bestätigte Systemwerte sind aktiv markiert. [Control Center](docs/NATIVE_CONTROL_CENTER.md)
- Für Glas zwischen Wallpaper-Brechung, Alpha-Komposition und nativem Backdrop unterscheiden. Capture und Lesezugriff auf fremde Fensterpuffer gehören nicht zum Produktpfad. Zwei Ausnahmen, von Ben freigegeben: das kurz gehaltene Bild beim [Zurückholen eines Fensters](docs/SECURITY.md) (27. Dezember 2026) und das seit 0.36.0 standardmäßig eingeschaltete, abschaltbare [Mitlesen der Fenster unter dem Glas](docs/LIQUID_GLASS_RENDERER.md#mitlesen-seit-0350) (28. Dezember 2026). [Material](docs/LIQUID_GLASS_RENDERER.md)

- Verwende freistehende Icon- und Textaktionen mit festem Hit-Test, eigenständigen Hover-/Pressed-Zuständen und sichtbarem Tastaturfokus. Nutze Zeilenhervorhebungen für Listen und Flächen für funktionale Gruppierung oder bewusst hervorgehobene Aktionen. Prüfe neue gemeinsame Styles am tatsächlichen Desktop. [Visueller Audit](docs/VISUAL_QUALITY_AUDIT.md)
- NexShell Start bleibt ein Dock-Zustand. App-Empfehlungen lernen lokal nach Opt-in, bleiben während der Nutzung stabil und erlauben Ausschluss und Löschung. [Launcher](docs/INTELLIGENT_LAUNCHER.md) · [Empfehlungen](docs/APP_RECOMMENDATIONS.md)

- Bevorzuge eine gemeinsame Oberfläche, freistehende Icons bei klaren Aktionen, sichtbaren Tastaturfokus und Höhe nach Inhalt. Prüfe neue und geänderte Module im echten Desktop sowie auf wiederkehrende UX-Probleme. [Interaktion und Fokus](docs/UX_REFINEMENT_0.10.6.md)

- Unterscheide direkte Schnellaktionen, laufende Aktivitäten und komplexere Detailmodule. Dock-Klickflächen bleiben unabhängig von Icon-Animationen. [Interaktionsbericht](docs/INTERACTION_STABILITY.md)

- Neue UI verwendet die gemeinsamen Rollen, Controls und Bewegungsregeln des [Design Overhauls](docs/DESIGN_OVERHAUL.md). Atmosphärische Motive gehören ins Settings Center. Native Windows-Integration und lesbare Kontrastalternativen bleiben Teil der Gestaltung.

- **Island First.** Neue Module und gewöhnliche Interaktionen nutzen die zusammenhängende Dynamic Island mit ihrer Navigation, Zustandsverwaltung, Materialdarstellung und größenabhängigen Ansichten.
- **Dock Second.** App-Suche, laufende Fenster, Vorschauen, Overflow und appbezogene Aktionen gehören zur zusammenhängenden Dock-Oberfläche.
- Neue Module erhalten keine sichtbaren Einzel-, Dialog- oder Pop-up-Fenster und keine eigenen Taskleisten- oder Alt-Tab-Einträge. Interne HWNDs und Composition-Elemente dürfen die gemeinsame Oberfläche unterstützen. Das Settings Center und technisch notwendige native Windows-Dialoge sind zulässige Ausnahmen. Weitere Abweichungen brauchen ausdrückliche Nutzerfreigabe.
- Flache Settings-Abschnitte, direkte Modulziele und eingebettete Dock-Aktionen haben Vorrang. Bevorzuge kompakte Standardzustände und vergrößere Ansichten bei konkretem Listen-, Editor- oder Bestätigungsbedarf. [UX-Polish-Bericht](docs/UX_POLISH.md)
- Neutrales Liquid Glass, kompakte Informationshierarchie und sofortiger Beginn beider Hover-Übergänge gelten phasenübergreifend. Aktive Eingabe, Datei-Drops und absichtlich fixierte Ansichten bleiben geschützt. [Produktspezifikation](docs/PRODUCT_SPEC.md) · [Designsystem](docs/DESIGN_SYSTEM.md)

- Die [Menüleiste oben](docs/MENU_BAR.md) ist eine freigegebene, einschaltbare Ausnahme von der Regel gegen eigene Modulfenster. Ist sie an, zeigen Dock und Island nichts doppelt, was die Leiste schon zeigt. Reservierter Bildschirmplatz braucht einen geprüften Rückweg, auch nach einem Absturz.

- Die [Suche](docs/SEARCH.md) in der Bildschirmmitte ist eine von Ben gewünschte Ausnahme von der Regel gegen eigene Modulfenster. Sie fragt nur den lokalen Windows-Suchindex, speichert und protokolliert keine Eingaben.

- Phone Connect verwendet die bestehende Island-Hülle. Die Browseransicht auf dem Smartphone ist der ausdrücklich vorgesehene zweite Endpunkt. Eine verschlüsselte Verbindung und die Bestätigung am PC sind Voraussetzungen für Transfers und Fernsteuerung. Im eigenen WLAN verschlüsselt der einmalige Schlüssel aus dem QR-Code, sonst TLS. Standard ist der Weg ohne Konto und ohne Zusatzprogramm. Die Bestätigung zeigt die Rechte an, die sie erteilt. Die Einrichtung verlangt weder Port noch Adresse. [Sicherheitsmodell](docs/PHONE_CONNECT_SECURITY.md)

- Gaming- und Performance-Ansichten bleiben in der bestehenden Dynamic Island. Messungen sind passiv, lokal, zeitlich begrenzt und respektieren vorhandene Windows-Rechte. [Messquellen](docs/HARDWARE_MONITORING.md)

- Datenschutz, Kamera, OBS und Livechat bleiben in derselben Island. Kamera und Ausgabeaktionen brauchen eine ausdrückliche Nutzeraktion. Bestätige fremde Aufnahmeaktivität nur mit belastbarer Quelle. [Datenschutz](docs/PRIVACY.md) · [Streaming](docs/STREAMING.md)

- Produktivstart verwendet den vorhandenen Windows-Desktop. Keine künstliche Desktop-Fläche und keine Änderungen an Wallpaper oder Explorer. Die Taskleiste blendet nur der eingeschaltete [Ersatz](docs/TASKBAR.md) aus. Flüssige Interaktion und stabiles Laufzeitverhalten haben Vorrang. 150 MiB Working Set bleibt ein historischer Richtwert. [Beta-Audit](docs/BETA_AUDIT.md)

- Unsichtbare Teile eigener Fenster dürfen nie Klicks anderer Programme abfangen. Prüfe das aus einem fremden Prozess mit `--desktop-dock-hover`. Die Enden des Docks stehen still, solange der Zeiger darauf liegt. [Klicks](docs/LIQUID_GLASS_RENDERER.md#klicks) · [Vergrößerung](docs/WINDOW_SUCTION.md#vergrößerung)

- Flüssigkeit zählt am Bildschirm, nicht im eigenen Takt: Windows lässt Bilder aus, ohne es dem Programm zu melden. Prüfe Bewegungen mit einem Film des Bildschirms im Prüfwerkzeug. Fenster von NexShell kehren nach fremdem Verschieben an ihren Platz zurück. [Einsaugen](docs/WINDOW_SUCTION.md#messung-für-0330) · [Mehrere Bildschirme](docs/INTERACTION_STABILITY.md#dock-auf-mehreren-bildschirmen)
