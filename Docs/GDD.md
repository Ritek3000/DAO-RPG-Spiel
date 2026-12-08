# DAO-RPG: Game-Design-Dokument

Stand 08.12.2026. Regelquelle ist das Wiki zu **Die Alte Ordnung** (Ordner `wiki_als_md`). Fest entschieden ist nur, was in Abschnitt 5 steht. Alles andere ist ein Entwurf, den Fabian ändern kann. Titel und Ortsnamen des Abenteuers sind Arbeitstitel.

## 1. Worum es geht

Ein taktisches 3D-Rollenspiel für eine Person am PC. Du führst eine Gruppe von vier Figuren durch eine düstere Welt, erkundest in Ruhe und kämpfst auf einem 1-Meter-Raster. Vorbild ist die Art von Spiel wie Solasta (3D, Gruppentaktik, Höhen, Licht). Inhalte, Namen und Regeln sind eigene bzw. aus Die Alte Ordnung.

**Was es besonders macht**

- Keine Stufen, keine Runden, keine Lebenspunkte.
- Ein Zeitstrahl aus Initiative und Verzögerung: Wer schnell handelt, ist öfter dran.
- Wunden schwächen jede Probe. Fünf Wunden machen handlungsunfähig.
- Licht ist eine Ressource, die Finsternis eine Bedrohung.
- Über Gegner weiß man nur, was man sieht.

## 2. Setting

**Welt.** Ghen. Der Staub verschluckt tagsüber die Sonne, nachts verdichtet er sich zur Finsternis. Sie dämpft Schall, halbiert den Schein jeder natürlichen Lichtquelle und verändert, was lange in ihr bleibt. Ton: Dark Fantasy, bodenständig, knappe Mittel.

**Abenteuer des Vertical Slice (Vorschlag): „Der Turm von Kaltmark“.** Estorien, Dauerregen, ein verfallener Grenzturm an der Nordgrenze. Laut Wiki werden Verbrecher zum Grenzdienst abkommandiert und viele desertieren. Hier haben Deserteure den Turm übernommen und plündern die Straße. Seit einigen Nächten verschwinden auch sie, denn unter dem Turm ist etwas geöffnet worden. Die Gruppe soll Vermisste finden und entscheidet am Ende, ob sie den Zugang verschließt oder erkundet.

## 3. Gruppe und Figuren

Eine Figur besteht nach Wiki aus **Abstammung** (neun Völker), **Kultur** und **Profession** (sieben Grundprofessionen mit Spezialisierungen). Das Wiki empfiehlt, dass jede Figur eine klare Nische hat.

**Vorschlag für die vier Figuren des Slice** (fertig gebaut, später selbst erstellbar):

| Nische | Grundprofession und Spezialisierung | Abstammung | Kann vor allem |
| --- | --- | --- | --- |
| Front | Kämpfer:in (Söldner) | Zwerg | Nahkampf, Schild, Rüstung |
| Fernkampf | Wildnisläufer:in (Jäger:in) | Grauvolk | Bogen, Sinne, Fährten |
| Heimlichkeit | Gassenläufer:in (Dieb:in) | Mensch | Schleichen, Schlösser, Fallen, Wurfmesser |
| Zauberei | Magier:in (Gossenmagier) | Mensch | Licht, ein Angriffs- und ein Schutzzauber |

Jarl und Silja aus dem Prototyp sind Platzhalter mit erfundenen Werten und werden durch diese Figuren ersetzt.

**Entwicklung.** Erfahrungspunkte werden direkt in Attribute, Fertigkeiten, Merkmale und Fähigkeiten gesteckt. Das Wiki empfiehlt EP für erreichte Etappen, gleich viel für alle und höchstens 50 je Sitzung. Im Spiel: EP je Abschnitt des Dungeons.

**Mehr Auswahl** (alle Völker, Kulturen, Mystik) kommt nach dem Slice.

## 4. Kernschleifen

**Große Schleife:** Auftrag annehmen, erkunden, kämpfen oder umgehen, rasten und versorgen, weiter vordringen, abschließen und steigern.

### 4.1 Erkunden

- Freie Bewegung der Gruppe in Echtzeit, Raster erst im Kampf.
- Handlungen kosten Spielzeit in Viertelstunden (Wiki-Modus Erkundung): Absuchen, Schlösser, Fallen, Schleichen, Klettern, Lauschen, Untersuchen.
- Proben würfelt das Spiel. Was eine Figur nicht bemerkt hat, sieht auch der Spieler nicht.
- Knappe Dinge: Licht, Zeit, Verbandszeug.
- Gespräche laufen ohne Zeitmaß (Modus Freies Spiel), mit Proben auf Gesellschaftsfertigkeiten.

### 4.2 Kampf (Modus Initiative)

- INI-Probe auf Wahrnehmung, danach Zeitstrahl: jede Handlung schiebt um ihre VZ.
- Aktionen: Attacke, Schuss oder Wurf, Laden, Zielen, Bewegen, Zauber, Sich sammeln, Sich orientieren.
- Reaktionen: Parade, Ausweichen, Schildabwehr. Sie kosten Zeit auf dem Zeitstrahl.
- Kampfwürfel (blau, schwarz, gelb, weiß, orange) werden bei der Ansage gewählt.
- Schaden minus Schutz, geteilt durch Körperkraft, ergibt Wunden.
- Höhe, Deckung, Licht und Sichtlinie entscheiden mit.

### 4.3 Rasten

| Ruhephase | Dauer | Wirkung nach Wiki | Im Slice (Vorschlag) |
| --- | --- | --- | --- |
| Kurze Rast | 1/4 h | Erschöpfung weg | fast überall, wenn keine Gegner nah sind |
| Rast | 1 h | zusätzlich eine Regenerationsprobe -IV auf einem Gebiet | an gesicherten Plätzen |
| Schlaf | 1/3 Tag | Regenerationsprobe auf allen Gebieten | nur im Lager vor dem Turm |

Jede Rast verbraucht Zeit und Licht. Wer trödelt, trifft auf wachsame oder neue Gegner.

## 5. Feste Entscheidungen

| Thema | Regel im Spiel |
| --- | --- |
| Raster | 1 m je Feld. Jeder Schritt zählt 1 m, auch diagonal und über eine Höhenstufe. |
| Verdeckte Gegner | INI, Zielwerte, Würfe, Schutz, Körperkraft, GS, Waffenwerte, Nachteile und Wunden bleiben unsichtbar, auch indirekt über Anzeigen, Zeitstrahl und Protokoll. |
| Kampfwürfel | nach `spielregeln/kampf_bewegung/aktionen_reaktionen.md` |
| Schwarze Würfel | Ihr Ergebnis aus der Attacke-Probe zählt als Zusatzschaden. |
| Wände | Kein Angriff durch Wände. Kisten sind niedrig. |
| Bewegung beim Kämpfen | Angreifer bewegen sich nur vor dem Angriff (volle Reichweite), Verteidiger nur nach der Verteidigung (max. 1 m). Laden, Waffe ziehen und Zielen gehen in der Bewegung. |
| Platzbedarf | Waffen mit mittlerer Reichweite brauchen vorn und auf einer Seite nach Wahl Platz (2 × 2 Felder), Waffen mit hoher Reichweite rundum (3 × 3). Wände, Kisten, Stufen ab zwei Ebenen und stehende Figuren außer dem Gegenüber geben dann Nachteil 1 auf Attacke und Parade, höchstens einmal. Kurze Waffen und Fernwaffen sind ausgenommen. |
| Bewegung des Ziels (Fernkampf) | Im Nahkampf ±0. Sonst +2, wenn das Ziel bei seiner letzten Handlung stand, ±0, wenn es dabei auf den Schützen zu oder von ihm weg lief, -1, wenn es quer lief. |
| Deckung (Fernkampf) | Kiste oder Kante direkt vor dem Ziel: -1 (halb verdeckt), -2, wenn sie zwei Ebenen über dem Ziel liegt (ein Viertel sichtbar). |
| Hocke und Liegen | Eigene Handlung (VZ 6, aus dem Liegen 12), gilt als Bewegung. Gegen solche Ziele Nahkampf +1 / +2, Fernkampf -1 / -2, aber erst ab mehr als 3 m. Zum Laufen muss man erst aufstehen. |
| Eigenständigkeit | Kein Klon von Solasta: eigene Namen, Orte, Figuren und Gestaltung. |

## 6. Umfang des Vertical Slice

Ziel: ein komplett spielbares Abenteuer von **1 bis 2 Stunden** von Hauptmenü bis Abspann.

**Ein Dungeon in drei Abschnitten**

| Abschnitt | Inhalt | Gegner (aus dem Wiki) | Kämpfe |
| --- | --- | --- | --- |
| Hof und Turm | Annähern, Wachen umgehen oder angreifen, Höhen | Wegelagerer, Miese Schläger | 2 |
| Keller und Zisterne | Licht, Fallen, verschlossene Türen, Klettern | Höhlenratten | 2 |
| Gruft darunter | Finsternis, Rätsel um den Verschluss, Abschluss | Schänder (Ghul), lichtscheu, anfällig für Feuer | 1 bis 2 |

Dazu ein Anführer der Deserteure (Werte: Soldat mit Arkebuse), mit dem man auch verhandeln kann.

**Gehört nicht in den Slice:** Reisemodus, Handel und Handwerk, alle Völker und Domänen, Orden, mehrere Dungeons, Mehrspieler, Vertonung der Dialoge.

## 7. Feature-Liste nach Phasen

**Schon da (Prototyp, Szene `Assets/Game/Scenes/Kampf.unity`):** Raster mit Höhen, Zeitstrahl, Proben, Nahkampf mit Parade und Ausweichen, Kampfwürfel, Wunden, einfache Gegner-KI, verdeckte Gegnerwerte, Regeltests.

### Phase 1: Kampf vollständig

- [ ] Fernkampf: Wurf, Schleuder, Bogen, Armbrust, Laden, Zielen, Deckung, Ausweichen, Schildabwehr
- [ ] Schilde und Kampfstile
- [ ] Licht und Sicht: Lichtstufen, Fackeln, Finsternis, Blendung
- [ ] Zustände: liegend, geduckt, Bedrängnis, Furcht, Erschöpfung, handlungsunfähig
- [ ] Magie: Domänen Licht und Feuer, Schaden als Preis, Patzer
- [ ] Sich orientieren, 1 m Bewegung beim Sich sammeln
- [ ] Gegnertypen: Fernkämpfer, Ratten, Ghul mit Anspringen
- [ ] Balancing mit Simulationen

**Fertig, wenn** jede Figur ihre Nische im Testkampf ausspielen kann.

### Phase 2: Figuren und Gruppe

- [ ] Datenmodell für Abstammung, Kultur, Profession, Fertigkeiten, Fähigkeiten, Merkmale
- [ ] Vier fertige Figuren, Figurenbogen im Spiel
- [ ] Charaktererschaffung (Wiki-Empfehlung 100 Charakterpunkte)
- [ ] Inventar, Ausrüstung, Behinderung, Zustand und Stabilität
- [ ] Erfahrung und Steigerung
- [ ] Speichern und Laden

**Fertig, wenn** eine Gruppe erstellt, gespeichert und geladen werden kann.

### Phase 3: Erkunden

- [ ] Freies Laufen, Wechsel in den Kampf mit Überraschung
- [ ] Spielzeit, Licht und Verbrauch
- [ ] Schleichen, Fallen, Schlösser, Türen, Kisten, Klettern
- [ ] Kurze Rast, Rast, Schlaf, Erste Hilfe
- [ ] Gespräche mit Proben

**Fertig, wenn** ein Testlevel ohne Eingriff von außen durchspielbar ist.

### Phase 4: Inhalt

- [ ] Leveldesign des Turms
- [ ] Questkette, Dialoge, Texte
- [ ] 3D-Modelle und Animationen statt Grundformen (Blender, ggf. Meshy)
- [ ] Geräusche und Musik

**Fertig, wenn** das Abenteuer von Anfang bis Ende spielbar ist.

### Phase 5: Feinschliff

- [ ] Hauptmenü, Einstellungen, Pause
- [ ] Kamera, Bedienung, Verständlichkeit
- [ ] Einführung in Zeitstrahl und Kampfwürfel
- [ ] Windows-Build zum Verteilen

**Fertig, wenn** jemand ohne Regelkenntnis den Build allein durchspielen kann.

## 8. Offene Fragen an Fabian

1. **Abenteuer.** Passt der Grenzturm in Estorien, oder gibt es ein eigenes Abenteuer, das du lieber umsetzen willst?
2. **Gruppe.** Passen die vier Nischen? Vorschlag Magier:in statt Mystiker:in, weil die Zuordnung der Domänen zu den Höheren Mächten im Wiki erst teilweise feststeht.
3. **Charaktererschaffung im Slice.** Volle Erschaffung oder zuerst nur fertige Figuren? Vorschlag: erst fertige Figuren.
4. **Tod.** Was passiert bei Handlungsunfähigkeit und Exitus? Vorschlag: Handlungsunfähige stehen nach dem Kampf versorgt wieder auf, Exitus ist endgültig, Spielende erst, wenn die ganze Gruppe am Boden liegt.
5. **Reaktionen und Balance.** Jede Parade kostet die volle Waffen-VZ. In je 300 simulierten Kämpfen des Prototyps (2 Platzhalter-Helden gegen 3 Wegelagerer) gewannen die Helden mit „immer abwehren“ 14 %, mit „nie abwehren“ 67 %. Ist das gewollt?
6. **Licht.** Wie hart soll der Mangel sein: Fackeln zählen und ausgehen lassen, oder nur Stimmung mit Nachteilen?
7. **Rechte.** Darf das Spiel Namen und Texte aus Die Alte Ordnung verwenden? Das GitHub-Repo ist öffentlich.
8. **Sprache und Plattform.** Vorschlag: nur Deutsch, nur Windows.
