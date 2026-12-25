# Simulierte Küche und 3D-Ansicht

**Idee.** Die automatische Küchenzeile gibt es noch nicht, ihre Steuerung schon. Statt echter Geräte antwortet ein
Simulator, und eine 3D-Ansicht zeigt, was passiert. Später ersetzt man die virtuellen Geräte **eins nach dem anderen**
durch echte (ESP32). Die Steuerung merkt davon nichts, weil beide dieselben Nachrichten schicken.

```
Browser (3D-Ansicht) ── HTTP ──► Api ── MQTT ──► Broker ──► Simulator (virtuelle Geräte)
   zeigt an, schickt               │                   └──► echte Geräte (später)
   Änderungen am Bauplan           ├─ Bauplan (Datenbank)
                                   ├─ KitchenPlanner:  Maschinenrezept → Checkliste
                                   └─ KitchenRunner:   Checkliste abarbeiten
```

## Ausprobieren

1. In `.env` (Vorlage `.env.example`):
   ```
   COMPOSE_PROFILES=broker,simulation
   MQTT_HOST=mqtt
   ```
   Läuft schon ein Broker in Home Assistant: nur `simulation`, und `MQTT_HOST` bleibt dessen Adresse.
2. `podman compose up -d --build`, dann `http://localhost:8081` → Jobs → **Küche**.
3. Reiter **Bauen** → "Standardküche aufstellen". Der Knopf ersetzt nach Rückfrage auch eine vorhandene Küche.
4. Reiter **Kochen** → Demo "Zwei Beispielrezepte gleichzeitig" → Zeitraffer 10× → "Demo starten".

**Demo** ist nur zum Zuschauen: Sie braucht keinen Job, legt nichts an außer den Beispielprodukten und verbraucht nichts, auch nicht den Inhalt
der simulierten Schränke. Deshalb geht sie beliebig oft. Zur Auswahl stehen alle Beispielrezepte einzeln und jedes eigene Rezept mit Maschinenrezept. Nur das Geschirr
wird schmutzig, der Knopf "Aufräumen" bringt es zurück.

**Mit einem richtigen Job:** Rezept und Job anlegen, dann taucht er im Reiter "Kochen" auf. Beispielrezepte gibt es mit
`POST /api/dev/seed`, siehe [`README.md`](README.md). Kocht eine neue Version sie besser, bringt die App sie beim Start selbst auf den neuesten Stand.
Hast du eins geändert, gehört es dir und bleibt, wie es ist (`Recipe.IsSample`).

**Probelauf** ist an, solange alle Geräte simuliert sind: Der echte Bestand ändert sich nicht, und der Job bleibt geplant. Ohne
Probelauf reserviert und verbraucht der Job die echten Zutaten.

**Alles ist Handarbeit?** Dann hat das Rezept noch kein Maschinenrezept. Auf der Rezeptseite "Anlegen", den Vorschlag prüfen,
speichern. Wie das zusammenhängt: [`machine-recipes.md`](machine-recipes.md).

**Ohne Container**, z. B. zum Debuggen in Rider: Broker mit
`podman run --rm -p 127.0.0.1:1883:1883 -v ./docker/mosquitto.conf:/mosquitto/config/mosquitto.conf:ro,z docker.io/library/eclipse-mosquitto:2`,
dann Api (mit `Mqtt__Host=localhost`), Web und Simulator starten. Weil Web und Api dann verschiedene Adressen haben, einmal in
der Browser-Konsole der 3D-Seite `localStorage.apiBase = "http://localhost:5055"` eintragen.

## Was die Küche tut

- **Kann es keine Station, macht es ein Mensch.** Die Küche hält an und fragt ("Von Hand zugeben: 1 Zwiebel"). Deshalb
  funktioniert schon eine leere Küche, und jede Station nimmt ein Stück Arbeit ab.
- **Vor dem Start wird geprüft**, ob alle nötigen Geräte da sind, keine Störung haben und die Behälter reichen.
- **Geht etwas schief, wartet alles, was davon abhängt, und sie fragt:** wiederholen, von Hand erledigen oder Not-Aus. Sie rät nie. Ein
  zweiter Topf darf weiterkochen, Milch, die auf ein klemmendes Band wartet, brennt sonst an.
- **Beim Dosieren zählt, was schon im Topf ist.** Nach einer Störung wird nur der Rest dosiert. Weiß niemand, wie viel drin
  ist (Gerät weg), gibt es kein "Wiederholen".
- **Nach dem Not-Aus** läuft der Job weiter als "läuft", bis man auf seiner Seite einträgt, was verloren ist.

## Wie die Zutaten in den Topf kommen

```
        A  [ Vorratsschrank ]                                    Dose: Schrank → Aufzug → Band → Greifer → Topf → Spülmaschine
        u                             Auslauf
Spüle   f  Ausgabe 1  Herd links | Karussell  Herd rechts  Rührer  Ausgabe 2  Spülmaschine  Kühl-Gefrier-Kombi
        z  ══════════════════════════════ Band ══════════════════════════════════════
        u
        g  [ Topfschrank ]                                       Topf: Topfschrank → Aufzug → Band → Herd
```

| Woher | Wofür | Was simuliert wird |
|---|---|---|
| **Gewürzkarussell** | Salz, Pfeffer, Zucker … bis zu acht | Löffel wird unter den Behältern gefüllt und gewogen, über dem Topf umgedreht |
| **Auslauf am Herd** | Wasser, Öl, Essig | Schwenkrohr. Wasser aus der Leitung mit Druck, Ventil, Durchflussmesser und Leck, dazu zwei Flaschen mit Pumpe |
| **Abgießer** (der Strich neben Herd links) | Wasser wieder hinaus | siehe "Abgießen" |
| **Dosierer** | eine Zutat in großer Menge, z. B. Reis | eigener Behälter, wird leer. Der Topf fährt zu ihm |
| **Wasseranschluss** | Wasser, wenn der Topf dorthin fahren soll | wie beim Auslauf, ohne Flaschen |
| **Schrank, Kühlschrank, Gefrierschrank, Kombi** | alles andere | füllt die Menge in eine Dose. Gekühltes und Gefrorenes kühlt den Topf ab, Gefrorenes muss erst auftauen |

- **Der Planer nimmt zuerst Karussell oder Auslauf**, dann einen Dosierer, dann den Schrank mit dem größten Vorrat, sonst fragt er einen Menschen. Aus dem Schrank
  kommt nur, was als dosierbar eingetragen ist: Eine ganze Zwiebel gehört nicht in den Topf.
- **Das Band trägt immer nur eins**, einen Topf oder eine Dose. Zum Arbeiten schiebt es den Topf auf die Station, dadurch ist es für
  die Dosen frei.
- **In eine Dose passt 1 l oder 1 kg.** Mehr kommt in mehreren Fahrten.
- **Das Band kommt 0,6 m weit** (bis zur Mitte der Station, `BeltTrack.Reach`). Steht etwas zu weit weg, sagt die Küche das vor dem
  Start. So merkt man beim Planen, ob es auch in echt passen würde.
  **Ans Band stellen** (unter "Bauen") schiebt ein Gerät an den nächsten freien Platz, `BeltDock.cs` sucht ihn. Ist noch
  etwas Abstand, überbrückt ihn im Modell eine kurze Rollenbahn.

### Wer bewegt was?

Nichts gleitet von selbst. Jeder Handgriff hat ein Bauteil, das ihn ausführt:

| Wo | Was | Wie es funktioniert |
|---|---|---|
| auf dem Band | das Band | fährt an und bremst sanft |
| Band ↔ Herd, Rührer, Ausgabe | **Schieber mit Elektromagnet** | fährt am Band entlang, legt den Magneten an den Topf und schiebt oder zieht ihn. Magnet aus, Arm zurück |
| im Aufzug | **Rollen** im Boden der Kabine | ziehen Topf oder Dose herein und fahren sie wieder hinaus |
| Schrank ↔ Aufzug oder Band | **Rollen** hinter der Öffnung | fahren Dosen, Behälter und Töpfe durch die offene Klappe hinaus und zurück |
| im Schrank | Shuttle | siehe "Fächer und Shuttle" |
| Band → Topf | Greifer | siehe "Der Greifer kippt es hinein" |
| Band ↔ Spülkorb | **Wendearm** | hebt hoch, dreht um 180°, stellt kopfüber hinein. Sonst bliebe Wasser darin stehen |

- **Der Arm ist eine Schubkette.** Ihre Glieder lassen sich nur in eine Richtung knicken: Aufgerollt passt sie in ein Gehäuse von der Größe
  einer Faust, ausgefahren ist sie steif wie eine Stange. So öffnen auch elektrische Dachfenster. Eine starre Stange müsste zurückgezogen 33 cm
  in den Raum ragen. Auch der Greifer und der Wendearm fahren damit aus.
- **Ein Magnet reicht für beide Richtungen.** Ein einfacher Stempel könnte nur schieben, nicht ziehen. Töpfe für Induktion sind magnetisch.
- **Band, Herde, Rührer und Ausgaben sind gleich hoch.** Über eine Kante ließe sich ein voller Topf nicht schieben. In echt heißt das: den Herd
  bündig einbauen und die Fuge zum Band klein halten.
- Der Schieber schafft 0,2 m/s (`BeltSlider.cs`). Schneller würde Suppe überschwappen.

> In echt: ein Haltemagnet mit 24 V und etwa 100 N, ein Schrittmotor mit Riemen am Band entlang und eine Schubkette mit eigenem
> Schrittmotor für den Arm. Fertige Fensterantriebe sind stark genug, aber viel zu langsam. Schneller geht es mit einer Industriekette ("rigid
> chain") oder einer aus dem 3D-Drucker. Ohne Strom
> lässt der Magnet los, der Topf bleibt dann einfach stehen.

### Würzen am Herd

Eine Station pro Gewürz würde schnell die ganze Arbeitsplatte füllen, und der Topf müsste für jede Prise Salz vom Herd. Deshalb kommen
Gewürze und Flüssiges zum Topf:

- **Gewürzkarussell:** Pulver rutscht nicht durch ein Rohr, und eine Rutsche verklebt im Dampf. Deshalb fährt es in einem **Löffel** zum Topf:
  1. Der richtige Behälter dreht sich über den Löffel. Seine eigene Dosierschnecke füllt ihn, bis die Waage stimmt.
  2. Der Arm schwenkt über den Topf, der Löffel dreht sich um und klopft zweimal.
  3. Sofort zurück unter die Behälter, weg vom Dampf.
- **Fast nichts zu putzen:** Nur der Löffel berührt das Gewürz, und trockenes Pulver fällt von glattem Stahl fast ganz ab. Die Behälter bleiben
  trocken, und jeder hat seine eigene Schnecke. So mischt sich nichts.
- **In den Löffel passen 20 g** (`Carousel.MaxInSpoon`). Mehr kommt in mehreren Fahrten. Nach einem Not-Aus merkt er sich, was noch darin liegt, und
  nimmt kein anderes Gewürz dazu.
- Ein Motor dreht den Teller, ein zweiter die Schnecke des Behälters, der gerade vorne ist. Mehr Gewürze brauchen keine weiteren Motoren.
- **Auslauf:** Jede Flasche hat ihre eigene Schlauchpumpe. Sie misst durch ihre Umdrehungen, und das Öl berührt nur den Schlauch.
- **Dampf ist der Feind.** Über einem kochenden Topf verklumpt Salz. Beide stehen daneben und schwenken nur zum Dosieren einen Arm darüber.
- Der Arm des Auslaufs ist ein Teleskoprohr mit einem Schlauch darin: Geparkt ist er 8 cm kurz, sonst stieße er an die Wand. Eine Kurvenführung schiebt ihn beim
  Schwenken heraus.
- Er reicht 0,5 m weit (`SwingArm.cs`), von Mitte zu Mitte. Stehen sie zwischen zwei Herden, erreichen sie beide.
- Was darin ist, steht unter **Bauen** → Inhalt, wie bei den Schränken. Dort füllt man auch nach.

> In echt: Der Löffel ist nur aufgesteckt und kommt ab und zu in die Spülmaschine. Unter ihm sitzt eine kleine Wägezelle (100 g, auf etwa 0,1 g
> genau), gedreht wird er von einem kleinen Servo. Rohr und Schnecken lassen sich zum Spülen abnehmen. Für den Auslauf gehören Schläuche, die für Lebensmittel zugelassen sind.

### Abgießen

Einen heißen, vollen Topf zu kippen ist für eine Maschine schwer und gefährlich. Einfacher ist es, das Wasser herauszuholen:

```
Sieb → Schlauch → Drucksensor → Schlauchpumpe → Abflussrohr → offen über der Spüle
```

1. **Abkühlen.** Der Auslauf gibt kaltes Wasser dazu, bis der Topf etwa 80 °C hat. Fast kochendes Wasser verdampft im Schlauch, sobald die
   Pumpe daran saugt, und dann fördert sie nichts mehr. Über 90 °C lehnt der Abgießer ab. Nebenbei stoppt das Abkühlen das Garen.
2. **Pumpen.** Der Arm fährt über den Topf und senkt das Sieb bis auf den Boden. Die Pumpe schafft 1,5 l pro Minute.
3. **Aufhören, wenn Luft kommt.** Das merkt der Drucksensor: Unterdruck heißt Wasser, kein Unterdruck heißt Luft, sehr viel Unterdruck heißt
   verstopft. Dann läuft die Pumpe kurz rückwärts und bläst das Sieb frei. Klappt das nicht, fragt die Küche.
4. **Spülen.** Das Sieb parkt in einem kleinen Becken. Dort läuft heißes Wasser darüber, und die Pumpe zieht es durch den Schlauch. Der Herd muss
   darauf nicht warten.

- **Etwa 50 ml bleiben im Topf.** Für Nudeln ist das gut, die Stärke darin bindet die Sauce.
- **Der Herd ist dabei immer aus**, weil Heizen und Abgießen denselben Herd brauchen (`PlannedStep.Needs`). Auch der Greifer wartet: Der Arm
  liegt quer unter seiner Schiene (`UseStation.Blocks`).
- **Der Arm reicht 0,65 m weit** (`DrainArm.cs`) und hat zum Ausfahren einen eigenen Motor, weil die beiden Herde verschieden weit weg sind.
- **Wie viel Wasser übrig ist**, schätzt `PotEstimate.cs`: Trockenes saugt etwa das 1,75-fache seines Gewichts auf. Genau muss es nicht sein,
  denn gepumpt wird, bis Luft kommt.
- **Ohne Abgießer** oder zu weit weg gießt ein Mensch ab, und die Küche sagt, dass er fehlt.
- **"Sieb verstopfen"** unter Bauen löst die Störung zum Üben aus.

> In echt: ein Sieb aus Edelstahl mit etwa 1 mm großen Löchern, damit auch Reis drinbleibt. Dazu ein dickwandiger Silikonschlauch für Lebensmittel,
> ein dünner fällt beim Saugen zusammen. Kleine Bastelpumpen schaffen nur 0,1 l pro Minute, gebraucht wird eine mit 1 bis 2 l. Der Schlauch
> ist ein Verschleißteil. Couscous und Grieß sind zu fein dafür, und Öl oder Sauce gehört nicht in den Abfluss.

### Der Greifer kippt es hinein

Früher hob das Band die Dose einfach durch die Luft über den Topf. In echt geht das nicht, und von oben gekippt würde es spritzen. Jetzt hängt
über Band und Herden ein **Greifer an einer Schiene**:

```
Schiene  ══════╤═══════════
               │ 2 hinüber, dann hinunter
          ┌──┐ │
   1 hoch │▣ │ ▼
 ▔▔▔▔▔▔▔▔ Band   ╲▣╱  3 erst in der Öffnung kippen, langsam
                 │  │ Topf
```

- **Die Dose taucht 2 cm in den Topf ein**, bevor sie kippt. Je kürzer der Fall, desto weniger spritzt es. Sie dreht sich mit 40° pro Sekunde, und
  die Kante bleibt über der Mitte des Topfs.
- **Er wiegt mit, was er hält**, und kann deshalb auch nur einen Teil ausschütten.
- **Gefrorenes fährt in seinem eigenen Behälter zum Topf.** Der Greifer schüttet 150 g Erbsen aus, und der Behälter fährt zurück ins Gefrierfach.
  Das dauert etwa eine Minute, so schnell taut nichts auf, und keine Dose muss danach gespült werden.
- **Alles andere kommt weiter in Dosen.** Über dem Dampf würde Mehl im Behälter klumpen, und aus einem vollen Milchbehälter gießt niemand sauber
  200 ml. Die Regel steht in `RecipePlan.IsUsedDirectly`.
- **Bei Not-Aus hält er fest, was er hat.** "Wiederholen" schüttet nur noch den Rest. Bricht man ab, bittet die Küche beim nächsten Mal jemanden,
  den Behälter zurückzustellen (`StoredItem.IsOut`).
- **Ohne Greifer** kippt das Band wie früher. Das ist vereinfacht und so nicht nachzubauen.

> In echt: drei Schrittmotoren (zur Seite, vor und zurück, hoch und runter), ein Servo zum Kippen, eine Klaue und eine Wägezelle. Am ehesten
> gibt es das als Portal aus einem 3D-Drucker. Kabel und Motoren gehören aus dem Dampf heraus.

### Zwei Töpfe gleichzeitig

Gibt es zwei Herde am Band und mindestens zwei Töpfe mit Nummer, kochen zwei Rezepte eines Jobs gleichzeitig. Grießbrei und Couscous sind
zusammen nach etwa 19 statt 30 Minuten fertig.

Die Checkliste bleibt dabei **eine einzige Liste**. Zu jedem Schritt steht, was er für sich allein braucht (`PlannedStep.Needs`): Herd,
Band, Rührer, Topf, Dose. Daraus folgt eine einzige Regel:

> Ein Schritt fängt an, sobald alles fertig ist, was **vor ihm in der Liste** steht und **etwas davon auch braucht**.

```
1 Nudeln  Topf zu 'Herd links'      Band, Herd links
2 Nudeln  kochen, 10 min            Herd links           wartet auf 1
3 Sauce   Topf zu 'Herd rechts'     Band, Herd rechts    wartet auf 1, nicht auf 2
4 Sauce   erhitzen                  Herd rechts          wartet auf 3
```

So kann nichts zusammenstoßen, und niemand muss sich beim Programmieren merken, was sich mit was verträgt.

- **Jeder Topf behält seinen Herd**, bis sein Rezept fertig ist. Band, Aufzug und Rührer teilen sich beide.
- **Wer nur herumsteht, macht Platz.** Zum Quellen fährt ein Topf vom Rührer zurück auf seinen Herd.
- **In welcher Reihenfolge die Schritte in der Liste stehen**, schätzt `Timeline.cs`: Es geht immer mit dem Topf weiter, der als Nächstes
  Zeit hat. Liegt die Schätzung daneben, wartet einer etwas länger. Falsch wird dadurch nichts.
- **Die nächste Zutat ist schon unterwegs, während der Topf noch heizt oder ruht.** Sie soll genau dann vor dem Herd stehen, wenn er so weit ist:

  ```
  Couscous  ├──── auf 100 °C erhitzen, 2 min halten ────┤ schütten
                              ├ Schrank ┤ Aufzug ┤ Band ┤
                              └ Beginn = geschätztes Ende − geschätzter Weg
  ```

  Früher wäre schlecht: Eine wartende Dose belegt das Band, und der andere Topf bekommt nichts. Geschätzt wird aus Menge, Entfernung und
  Leistung des Herds (`UseStation.Estimate`, `RecipePlan.HeatUp`). Ist der Topf schneller fertig als gedacht, geht es sofort los. Das macht nur eine
  Küche mit Greifer (`RecipePlan.CanFetchAhead`, `DishPlan.PlanAhead`).
- Hat ein Job mehr Rezepte als Herde, rückt das nächste nach, sobald ein Herd frei wird.

### Fächer und Shuttle

In jedem Schrank stehen gleich große Fächer dicht an dicht, davor ist ein Gang. Darin fährt ein **Shuttle** zur Seite und in die Höhe,
zieht ein Fach heraus und bringt es zur **Öffnung** in der Wand. Nur dort sitzt die Waage. Vorbild sind automatische Lager.

```
von vorne                    von der Seite
┌──┬──┬──┬──┐                hinten   vorne
│  │  │  │  │                ┌──────┬────┐
├──┼──┼──┼──┤                │ Fach─┼►▣  │  1. leere Dose zur Öffnung
│  │▣ │  │  │                ├──────┤ │  │  2. Behälter holen, Menge in die Dose füllen
├──┼──┼──┼──┤                │ Fach │ ▼  │  3. Behälter zurück in sein Fach
│  │  │  │  │ ► Öffnung      └──────┴────┘  4. Dose hinausschieben
└──┴──┴──┴──┘                        Gang
```

- **Drei Motoren reichen für beliebig viele Fächer:** zur Seite, hoch und runter, Gabel. Bewegt wird immer nur ein Behälter, nicht der
  ganze Vorrat.
- **Ein Fach ist 14 × 15 cm groß**, im Topfschrank 30 × 20 cm. Wie viele hineinpassen, folgt aus der Größe des Schranks (`ShelfGrid.cs`).
  Jedes Produkt behält sein Fach (`StoredItem.Slot`).
- **Gefrorenes steht hinter isolierten Klappen**, die das Shuttle beim Herausziehen aufdrückt. Es selbst fährt im kühlen Teil und vereist
  deshalb nicht. Bei der Kombi bedient ein Shuttle beide Teile.
- **Vor der Öffnung ist eine Klappe.** Sie geht nur auf, solange etwas hindurchrollt: wenn das Shuttle etwas hinausgibt oder draußen genau
  davor etwas ankommt. In echt merkt das eine Lichtschranke. So bleibt im Kühlschrank die Kälte drin.
  Sie fährt nach oben auf, unter der Arbeitsplatte nach unten.
- **Band, Aufzug und alle Öffnungen liegen auf einer Linie** (`BeltLine` in `DefaultKitchen.cs`). Dann rollt alles geradeaus, und nichts muss um die
  Ecke. Die Schränke reichen dafür weiter nach vorne als üblich, dahinter ist Platz für Kabel. "Neben den Aufzug" stellt sie genau so hin.
- **An die Öffnung fährt das Shuttle immer von der Seite.** Dort liegen Rollen, auf denen vielleicht schon eine Dose steht.
- Der ESP32 weiß nach dem Einschalten nicht, wo es steht. Er fährt einmal zu den beiden Endschaltern und zählt ab da die Schritte.
- Fällt das Shuttle aus, macht man die Tür auf und nimmt den Behälter von Hand heraus.

> In echt: Behälter einer festen Größe kaufen, zum Beispiel kleine Gastronorm-Behälter, und das Raster danach ausrichten. Jeder braucht unten
> einen Auslass, den ein Motor an der Öffnung aufmacht. Am schwierigsten sind die Klappen im Gefrierfach: Sie müssen dicht schließen und
> trotzdem leicht aufgehen.

### Aufzug

Was höher oder tiefer hängt als das Band, kommt nicht von selbst dorthin. Ein Aufzug **am Band und direkt neben dem Schrank** (höchstens
10 cm Lücke) überbrückt das. Fehlt er, sagt die Küche es vor dem Start. "Neben den Aufzug" stellt den Schrank passend hin.

- Ein Aufzug kann mehrere Schränke bedienen, in der Standardküche den Vorratsschrank oben und den Topfschrank unten.
- Die Regel steht nur in `BeltAccess.cs`. Planer, Simulator und 3D-Ansicht fragen alle dort nach.
- Bei Not-Aus bleibt die Ladung in der Kabine. "Wiederholen" fährt von dort weiter.

> In echt braucht er eine **Bremse, die ohne Strom schließt**. Sonst fällt die Kabine, sobald der Motor ausgeht. Dazu Endschalter oben und
> unten, die den Motor direkt abschalten, und eine Verkleidung, damit niemand hineingreift.

### Töpfe, Dosen und Spülmaschine

Jeder Topf und jede Dose hat eine **Nummer**. Die Küche weiß immer, wo jedes Stück steht (Schrank und Fach), was darin war und wie
schmutzig es ist. Zu sehen im Reiter **Geschirr**.

```
Fach im Schrank → Band → Topf → Spülkorb → spülen → trocknen → irgendein freies Fach
```

- **Gespült wird erst, wenn es sein muss:** wenn der Korb voll oder nichts Sauberes mehr da ist. Der Knopf **Aufräumen** macht es sofort und
  räumt alles ein.
- **Volle Töpfe leert ein Mensch.** Die Küche fragt danach, bevor sie das nächste Rezept anfängt.
- **Ohne Spülmaschine** spült ein Mensch, und die Küche sagt, was wohin gehört. Ohne Topfschrank steht der Topf wie von selbst am Anfang des
  Bands und hat keine Nummer.
- **Ein neuer Schrank bringt drei Dosen mit**, ein neuer Topfschrank so viele Töpfe, wie hineinpassen. Mehr oder weniger: Reiter Geschirr.
- Nach Not-Aus steht vielleicht etwas mitten auf dem Band. Beim nächsten Start bittet die Küche einen Menschen, es wegzuräumen.

**Wann darf etwas noch einmal benutzt werden?** Alle Regeln stehen in `Hygiene.cs`, die schlimmste Zutat entscheidet:

| Was war darin? | Noch einmal ohne Spülen? |
|---|---|
| nur Wasser | für alles |
| Körniges ohne Tierisches (Nudeln, Reis, Zucker) | nur, wenn das Nächste dasselbe auch enthält. So kommt kein fremdes Allergen dazu |
| Milch, Öl, Sauce und alles Unbekannte | nein |
| Fleisch, Fisch, flüssiges Ei | nein, und auch nie ungespült zurück in einen Schrank |

Immer nur bis **2 Stunden** nach der letzten Zutat. Danach hilft auch Aufkochen nicht: Manche Keime hinterlassen Gifte, die das überstehen.

> Das sind vernünftige Startwerte, keine geprüften Vorschriften. Ob ein Greifer nach rohem Fleisch gespült werden muss, weiß die Küche noch
> nicht, denn sie hat noch keinen.

**Die Spülmaschine** ist eine kleine Gläserspülmaschine mit einem 40 × 40 cm großen Korb. Sechs Dosen passen hinein, oder ein Topf auf dem
Platz von dreien. Der Korb kommt zum Band und nicht das Geschirr in die Maschine: Er steht oben, der Wendearm stellt alles kopfüber auf feste
Plätze, dann fährt der Korb hinunter. So muss kein Greifer in die Maschine hineinreichen.

> Simuliert ist sie 46 cm tief, damit der Korb neben das Band passt. In echt etwa 47 × 52 × 75 cm, dann rückt das Band 6 cm nach vorne. Dazu 230 V, 3 kW, 2 Minuten je Programm. Eine normale Spülmaschine ginge auch, braucht aber zwei Stunden, also mehr
> Töpfe und Dosen. Auf den Aufzug für den Korb und das Umdrehen muss man sich beim Bauen am meisten einstellen, beides gibt es nicht fertig.

### Motor und Gewicht

Das Band fährt sanft an und bremst rechtzeitig, damit nichts überschwappt. Wie viel es bewegen kann, hängt vom Motor ab:

```
Kraft          = Drehmoment / Radius der Rolle (2,5 cm)
Reibung        = 0,3 × Gewicht × 9,81
Beschleunigung = (Kraft − Reibung) / Masse, höchstens 0,2 m/s²
```

| Motor, am 2,9 m langen Band | Moment an der Rolle | bewegt bis zu |
|---|---|---|
| Kleiner Schrittmotor (NEMA 17) | 0,4 Nm | 4,2 kg |
| derselbe mit Riemen 1:2,5 (Standard) | 1 Nm | 12,2 kg |
| Großer Schrittmotor (NEMA 23) | 1,9 Nm | etwa 24 kg |
| Getriebemotor | 5 Nm | etwa 65 kg |

Der **Aufzug** hebt gegen die Schwerkraft, deshalb schafft derselbe Motor dort viel weniger: der Standardmotor (1 Nm) etwa 3,7 kg. Die Kabine
selbst zählt kaum, ein Gegengewicht gleicht sie aus.

Zum Gewicht zählen Topf (1 kg), Dose (250 g, Edelstahl) und Inhalt. Reicht der Motor nicht, sagt die Küche das **vor** dem Start. Fährt
trotzdem etwas zu Schweres los (von Hand Zugegebenes kennt der Planer nicht), bleibt der Motor mit einer Störung stehen.

> Die Reibung ist geschätzt. In echt mit einer Federwaage messen, wie stark man am beladenen Band ziehen muss, und den Wert in
> `MotorDrive.cs` eintragen. Planer und Simulator rechnen beide damit.

### Inhalt der Schränke

Schrank unter **Bauen** antippen. Der Inhalt gehört nur zur 3D-Küche und liegt in der Datenbank (`StoredItems`).

- **Echten Bestand übernehmen** kopiert die Mengen eines Lagerorts. Produkte, die dort nicht liegen, bleiben im Schrank. Bei denselben
  Produkten gilt danach die echte Menge.
- **Hineinlegen** legt dazu, was es in echt nicht gibt. Beim Kochen wird nur dieser Inhalt weniger.

### Wasser

Für Wasseranschluss und Auslauf gilt dasselbe:

```
Hausanschluss → Absperrhahn → Magnetventil → Durchflussmesser → Auslauf
```

**Eine Pumpe braucht es nicht**, in der Leitung sind etwa 3 bar Druck. Nötig wäre sie nur bei Wasser aus einem Kanister. Der
Durchflussmesser ist der wichtigste Teil: Das Ventil weiß nur, dass es offen sein *soll*, nicht, ob etwas fließt.

| Knopf unter "Bauen" | Was passiert |
|---|---|
| Wasser abdrehen | Kein Druck. Beim Dosieren fließt 3 s lang nichts → Störung. Hahn zu und Druck weg sehen für den Sensor gleich aus |
| Leck auslösen | Es fließt, obwohl das Ventil zu ist. Nach 2 s wird abgesperrt, auch wenn niemand kocht |

Nach "Störung beheben" und "Wiederholen" kommt nur noch der Rest in den Topf.

> In echt: ein Magnetventil, das **ohne Strom zu** ist, und zusätzlich ein eigenes Absperrventil mit Lecksensor. Den Anschluss an die
> Trinkwasserleitung macht ein Installateur.

## Steuerungen (ESP32)

Ein Gerät ohne Steuerung verhält sich, als hätte es seine eigene. Wer es genauer will, stellt eine **Steuerung (ESP32)** auf und
schließt mehrere Geräte daran an (unter "Bauen", beim Gerät oder bei der Steuerung).

- **Jede Leitung bekommt einen passenden Pin**, umstecken geht von Hand. Welche Leitungen ein Gerät braucht, steht in `Wiring.cs`,
  welche Pins wofür taugen, in `Esp32.cs`.
- **Reichen die Pins nicht, wird das Anschließen abgelehnt.** Ein ESP32 hat 19 brauchbare Pins, die Standardküche 111
  Leitungen. Sie nimmt acht (Band & Aufzug, Vorrat, Kühlen, Töpfe, Spülen, Kochen, Greifer, Abgießen & Rühren), und stürzt eine
  ab, steht nur ihre Gruppe.
- **Daneben steht live, was auf der Leitung liegt.** So sucht man auch in echt Fehler: Bei einem Leck ist das Magnetventil aus, und der
  Durchflussmesser zählt trotzdem.
- **"Störung auslösen" lässt die Steuerung abstürzen.** Alles an ihr verstummt, der Herd geht aus, und ein laufender Befehl ist
  vergessen. Die Küche merkt das nach 8 Sekunden und fragt. "Störung beheben" startet sie neu.

| Pins | Warum (nicht) |
|---|---|
| 4, 13, 14, 16–19, 21–23, 25–27 | für alles Digitale |
| 32, 33 | auch analog, deshalb als Ausgang zuletzt |
| 34, 35, 36, 39 | nur Eingang. Brauchen für Schalter und Durchflussmesser einen eigenen Pull-up-Widerstand |
| 0, 2, 5, 12, 15 | nicht benutzt: entscheiden beim Einschalten, wie der Chip startet |
| 1, 3, 6–11 | nicht benutzt: USB und Flash-Speicher |

> Ein Pin liefert nur ein schwaches Signal mit 3,3 V. Motoren, Ventile und Heizung hängen in echt an einem Treiber oder Relais mit
> eigenem Netzteil, der ESP32 schaltet nur diesen.

### Was kann ich damit im Browser ausprobieren?

| Geht | Wo |
|---|---|
| Geräte an eine Steuerung anschließen, Pins umstecken | Bauen → Gerät oder Steuerung antippen |
| **ein einzelnes Teil bewegen**: Arm schwenken, pumpen, Klappe öffnen … | Bauen → Gerät antippen → Testen |
| zusehen, was auf jeder Leitung liegt | dort, beim Testen oder während die Demo läuft (Tempo 1× bis 10×) |
| eine Steuerung abstürzen lassen, Leck, Wasser weg, Sieb verstopft | dort, "Störung auslösen" und die Knöpfe daneben |
| einem einzelnen Gerät einen Befehl schicken | im Terminal, siehe unten |

**Testen** fährt ein Teil aus der Ruhestellung heraus, lässt es ein paar Sekunden so und bringt es zurück. Unter "Nachrichten" steht danach, was
genau über MQTT hin- und herging. Mit einem echten Gerät ist das der erste Schritt nach dem Verkabeln: Dreht der richtige Motor, und in die
richtige Richtung?

- Heizen, Dosieren und Wasser lassen sich so nicht testen. Ohne Topf wäre das gefährlich oder eine Sauerei.
- Es geht nur, wenn nichts kocht und an dem Gerät nichts mehr steht. Not-Aus beendet auch einen Test.
- Welches Gerät was kann, steht in `Wiring.TestablePartsOf`. Ein neues Teil braucht dort einen Eintrag, einen Fall in `MovePart` des virtuellen
  Geräts und einen Namen in `testPanel.js`.

**Eigenen Code auf den virtuellen ESP32 laden geht nicht.** Der Simulator spielt nur nach, was ein ESP32 nach außen tut. Sein Verhalten steht als C# in
`Simulator/Model/`, zum Beispiel `VirtualDrain.cs`. Eigene Programme testet man auf einem echten ESP32 am selben Broker, siehe "Eine echte Station bauen".

Einen Befehl von Hand schicken, hier die Spülmaschine. Die `id` im Befehl muss jedes Mal neu sein:

```bash
podman compose exec mqtt mosquitto_sub -C 1 -t smarthome/kitchen/layout      # der Bauplan, darin die Id jedes Geräts
podman compose exec mqtt mosquitto_sub -v -t 'smarthome/kitchen/<Id>/#'      # mitlesen, in einem zweiten Terminal
podman compose exec mqtt mosquitto_pub -t 'smarthome/kitchen/<Id>/command' \
  -m "{\"id\":\"$(uuidgen)\",\"action\":\"Wash\",\"seconds\":20}"
```

Nur, wenn gerade nichts kocht: Die Küche weiß von solchen Befehlen nichts. Hat der Broker ein Passwort (siehe "Eine echte Station bauen"), gehört hinter
`mosquitto_sub` und `mosquitto_pub` noch `-u <Name> -P <Passwort>`.

### Welche Steuerung für was?

Der normale ESP32 reicht für alles hier. Am einfachsten bekommt jedes große Gerät seinen eigenen, sie kosten wenig, und die Kabel bleiben kurz.

| Baustein | Wofür |
|---|---|
| **ESP32 (WROOM)** | Standard. Einer pro Gerät oder kleiner Gruppe, verbunden über WLAN und MQTT |
| **ESP32-S3** | wenn 19 Pins nicht reichen, er hat deutlich mehr. Pins vorher im Datenblatt prüfen, `Esp32.cs` kennt nur den WROOM |
| **MCP23017** (Pin-Erweiterung) | mehr Ein- und Ausgänge für Langsames wie Endschalter und Klappen. Nicht für die Schritte der Motoren |
| **Motortreiber**, z. B. DRV8825 oder TMC2209 | einer pro Schrittmotor. Der ESP32 schickt nur Schritt und Richtung |

**MQTT oder direkte Leitung?** Beides, für verschiedene Dinge:

- **MQTT** für Aufträge: "hole 200 g aus Fach 5". Da ist egal, ob es 50 ms länger dauert.
- **Direkte Leitung** für alles, was sofort oder auch ohne WLAN gehen muss: Endschalter, Lichtschranken, Not-Aus. Sie gehören an denselben ESP32
  wie der Motor, den sie anhalten. Der Not-Aus trennt zusätzlich den Strom.

## Eine echte Station bauen

### Den Broker ins Heimnetz lassen

Normalerweise ist der eigene Broker nur für die anderen Container erreichbar und hat kein Passwort. Ein ESP32 im WLAN kommt nicht heran. Zum
Freischalten in `.env`:

```
COMPOSE_FILE=docker-compose.yml:docker-compose.devices.yml
COMPOSE_PROFILES=broker,simulation
MQTT_HOST=mqtt
MQTT_USERNAME=kueche
MQTT_PASSWORD=<Ausgabe von: openssl rand -hex 16>
```

Danach `podman compose up -d`. Der ESP32 verbindet sich mit der IP-Adresse dieses Rechners, Port 1883, und denselben Angaben. Klappt das nicht,
sperrt meist die Firewall des Rechners den Port.

- Wer das Passwort kennt, kann jedes Gerät steuern, auch den Herd. Es steht im Programm des ESP32, gehört also nicht in ein öffentliches Repository.
- Die Verbindung ist nicht verschlüsselt. Im eigenen WLAN ist das vertretbar, nach außen nie: Port 1883 nicht im Router freigeben.
- Mit dem Broker von Home Assistant braucht es das alles nicht, der ist schon im Heimnetz und hat Benutzer.

### Motor und Treiber anschließen

Ein Schrittmotor (NEMA 17 oder 23) hängt nie direkt am ESP32. Dazwischen gehört ein Treiber, hier am Beispiel **DRV8825**:

| DRV8825 | wohin |
|---|---|
| STEP | Pin von `MotorStep` |
| DIR | Pin von `MotorDirection` |
| EN | Pin von `MotorEnable`. **Umgekehrt:** Der Treiber ist an, wenn der Pin auf 0 liegt |
| RESET, SLEEP | beide an 3,3 V, sonst bleibt der Motor stehen |
| GND | an GND vom ESP32 **und** vom Netzteil |
| VMOT | Netzteil 12 oder 24 V. Direkt daneben ein Kondensator mit mindestens 100 µF, sonst kann er beim Einschalten kaputtgehen |

- **Vor dem ersten Lauf den Strom einstellen**, sonst wird der Motor zu heiß. Übliche Platinen: Strom = 2 × Spannung am kleinen Drehregler (Vref). Für 1 A
  also 0,5 V. Mehr als etwa 1,5 A nur mit Kühlkörper und Lüfter.
- **Den Motor nie abziehen, solange Strom da ist.** Das zerstört den Treiber.
- Ein Impuls an STEP muss mindestens 2 µs dauern, die Pause danach auch.

### Das Gerät anmelden

In der 3D-Ansicht die Station (oder ihre Steuerung) auswählen und "Simuliert" ausschalten. Ab dann hält sich der Simulator heraus.

- **Ohne Steuerung:** die angezeigte Id ins Gerät übernehmen.
- **Mit Steuerung:** nur die Id der Steuerung übernehmen. Im `layout` stehen alle Geräte mit `controllerId` und `pins`, daraus kann sich
  der ESP32 selbst einrichten. Er hört dann auf die Befehle **aller** Geräte an ihm und meldet für jedes einzeln `state` und `result`.
 Mit einem echten Gerät ist auch der Zeitraffer aus.

Alle Nachrichten sind JSON. Der vollständige Aufbau steht in `Kitchen.Contracts/Stations/StationMessages.cs`.

| Thema | Richtung | Wann | Beispiel |
|---|---|---|---|
| `smarthome/kitchen/<id>/command` | an die Station | bei Bedarf | `{"id":"01a2…","action":"Dose","amount":200}` |
| `smarthome/kitchen/<id>/state` | von der Station | mindestens alle 2 s | `{"commandId":"01a2…","level":1800}` |
| `smarthome/kitchen/<id>/result` | von der Station | einmal pro Befehl, am Ende | `{"commandId":"01a2…","succeeded":true,"dosed":200}` |
| `smarthome/kitchen/layout` | an alle | alle 2 s, retained | `{"speed":1,"stations":[{"id":"…","kind":"Hob","controllerId":"…","pins":{"Heater":25,"TemperatureSensor":32},…}]}` |
| `smarthome/status` | an alle | bei Änderung, retained | `online` / `offline` |

Befehle je Gerät:

| Gerät | `action` | Felder |
|---|---|---|
| Dosierer, Wasseranschluss | `Dose` | `amount` in der Einheit des Produkts |
| Gewürzkarussell, Auslauf | `Dose` | dazu `targetStationId` (der Herd), `productId`, `unit` und `slot` (welcher Behälter). Ohne `slot` gibt der Auslauf Wasser |
| Abgießer | `Drain` | `targetStationId` (der Herd), `amount` und `unit`: so viel wird es ungefähr. Aufhören, wenn Luft kommt |
| Herd | `Heat` | `targetTemperature` (°C), `seconds` (Haltezeit **ab** Erreichen), `power` (Heizleistung in %, fehlt = voll) |
| Rührer | `Mix` | `seconds`, `power` (Drehzahl in %, fehlt = voll) |
| Schrank | `Fetch` | `productId`, `amount`, `unit`, `slot` (Nummer des Fachs), `isFrozen` (Gefrierfach der Kombi), `boxSlot` (Fach der leeren Dose). Füllt die Dose und schiebt sie aufs Band oder zur Öffnung am Aufzug |
| Topfschrank, Spülmaschine | `TakePot` | `slot`. Schiebt den Topf von diesem Platz hinaus |
| Spülmaschine | `TakeBox` | `slot`. Dasselbe mit einer Dose |
| Schrank, Topfschrank, Spülmaschine | `Store` | `slot`. Holt herein, was vor der Öffnung steht, und stellt es auf diesen Platz |
| Spülmaschine | `Wash` | `seconds`. Korb hinunter, spülen, Korb hinauf, trocknen |
| Aufzug | `Carry` | `fromStationId`, `targetStationId`. Eins davon ist das Band |
| Band | `MovePot` | von `fromStationId` zu `targetStationId`, Positionen stehen im `layout`. Ohne `fromStationId` wartet der Topf schon auf dem Band. Mit `isEmpty`: Jemand hat den Topf bei `fromStationId` gerade geleert |
| Band | `MoveBox` | `targetStationId`. Bringt eine leere Dose dorthin |
| Band | `TakePot` | keine. Nur in einer Küche ohne Topfschrank |
| Band | `EmptyBox` | `targetStationId` (Topf), `fromStationId` (Schrank, Aufzug oder Spülmaschine: wohin sie danach leer kommt). Eine Wiederholung macht dort weiter, wo die Dose steht |
| Schränke | `TakeContainer` | der ganze Behälter aus Fach `slot`, `amount`: so viel ist darin. Zurück mit `Store` und `isFrozen` |
| Greifer | `EmptyBox` | was vor `targetStationId` auf dem Band steht, in den Topf dort. Mit `amount` und `unit` nur so viel |
| alle, die sich bewegen | `Test` | `part` (Name der Leitung, siehe `Wiring.cs`), `seconds` (1 bis 10). Nur dieses Teil bewegen, so lange so lassen, zurück in die Ruhestellung. Nie heizen oder etwas ausschütten |
| Band | `Clear` | Jemand hat weggenommen, was bei `fromStationId` stand. Kein `result` |
| alle (`Refill` nur Dosierer) | `Stop`, `Reset`, `Refill` | keine, und auch kein `result` |

Regeln, die jedes Gerät einhalten muss:

1. **Ohne Steuerung ausschalten.** Bei `smarthome/status` = `offline` und wenn die Verbindung zum Broker abreißt.
2. **Dieselbe Befehls-`id` nur einmal ausführen.** MQTT darf eine Nachricht doppelt zustellen.
3. **Erst `result`, dann den neuen `state` schicken.** Ein `state` ohne `commandId` heißt sonst "Befehl vergessen".
4. **Beim Dosieren immer `dosed` melden**, auch bei einem Fehler.

Wo Töpfe und Dose sind (`pots`, `box`), meldet das Gerät, bei dem sie gerade sind, also Schrank, Aufzug, Spülmaschine oder Band. Das Band meldet
auch die Töpfe, die es auf eine Station geschoben hat (`at`). Karussell, Auslauf und Abgießer melden `arm` (wohin er zeigt), der Abgießer auch `strainer` (wo das Sieb ist), das Karussell `spoon` (was der Löffel macht), Schränke
`shuttle` (wo es ist und was es trägt), der Greifer `gripper`, das Band `slider` (sein Schieber), Schränke `hatch` (wie weit die Klappe offen ist), Aufzug und Schränke `rollers` (1 = hinaus, -1 = herein), Aufzug und Spülmaschine `height` (wie hoch Kabine oder Korb steht).

Was vor einen Schrank, den Aufzug oder die Spülmaschine soll, stellt das Band davor ab. Hereinholen müssen sie es selbst (`Store`, `Carry`).

`signals` im `state` ist freiwillig und nur zum Anzeigen: `{"signals":{"Heater":100,"TemperatureSensor":87.5}}`.

`Simulator/Model/VirtualStation.cs` macht genau das und ist als Vorlage gedacht.

> **Sicherheit.** Software ersetzt keinen Schutz. Ein echtes Heizgerät braucht zusätzlich einen Temperaturbegrenzer und einen
> Schalter, der den Strom trennt, beides unabhängig von WLAN und Programm. Außerdem gehört vor den Broker ein Passwort und vor
> die App `AUTH_PASSWORD`: Wer Nachrichten schicken kann, kann den Herd einschalten.

## Wo steht was im Code?

1. `Kitchen/Domain/Entities/Station.cs` → ein Gerät oder Möbelstück im Bauplan.
2. `Kitchen/Application/Cooking/KitchenPlanner.cs` → aus Maschinenrezept und Bauplan wird die Checkliste. **Hier anfangen**, wenn sich ändern
   soll, *was* die Küche tut.
   Daneben: `RecipePlan.cs` (ein Rezept), `PotEstimate.cs` (was im Topf ist), `Timeline.cs` (wer wann dran ist), `PlannedStep.cs` (die Regel für mehrere Töpfe), `DishPlan.cs` (welcher Topf, welche Dose, wann gespült wird) und `Hygiene.cs` (was noch einmal benutzt werden darf).
3. `Kitchen/Application/Cooking/KitchenRunner.cs` → führt die Schritte aus, Störungen, Not-Aus.
4. `Api/Stations/MqttStationGateway.cs` → verschickt Befehle, merkt sich Zustände, erkennt verstummte Geräte.
5. `Simulator/Model/` → Verhalten der virtuellen Geräte, ohne MQTT. `Pot.cs` ist die Physik, `VirtualTransporter.cs` das Band,
   `VirtualLift.cs` der Aufzug, `Motor.cs` der Antrieb von beiden, `VirtualShelf.cs` und `Shuttle.cs` die Schränke, `VirtualGripper.cs` der Greifer,
   `VirtualDishwasher.cs` die Spülmaschine, `VirtualDrain.cs` der Abgießer.
6. `Web/wwwroot/twin/js/` → 3D-Ansicht in einfachem JavaScript: `main.js` (Ablauf), `scene.js` (Kamera, Auswählen),
   `models.js` (Formen), `shelf.js` (Fächer und Shuttle), `reach.js` (Schubkette und Teleskoprohr), `glide.js` (gleichmäßige Bewegung), `cookPanel.js`, `picker.js`, `dishesPanel.js`, `buildPanel.js`, `contentsEditor.js`,
   `testPanel.js`, `wiringEditor.js` (Bedienung), `links.js` (Rohre, kleine Bänder, Kabel).
7. Tests: `Simulator.Tests` (Physik), `KitchenPlannerTests`, `DishPlanTests`, `HygieneTests`, und `Api.Tests/Integration/SimulatedKitchenTests.cs`, wo Api, Broker und
   Simulator zusammen ein Rezept kochen.

**Neues Möbelstück:** Wert in `StationKind`, Zeile in `twin/js/kinds.js`, Form in `models.js`.
**Neues Gerät** zusätzlich: `StationKinds.IsDevice`, Leitungen in `Wiring.SignalsOf`, Unterklasse von `VirtualStation`, neue `StationAction`, Fall in `RecipePlan.Add`.

## Entscheidungen

- **Keine Physik-Engine.** Fallende Nudeln sehen gut aus, sagen aber nichts über die Steuerung. Simuliert wird, was sie wirklich
  beeinflusst: Aufheizen dauert je nach Menge, Kaltes kühlt den Topf ab, Behälter werden leer, Wege brauchen Zeit, Geräte fallen aus.
- **Eigener Container statt Attrappe in der Api.** So läuft der ganze Weg über MQTT, auch Verbindungsabbrüche.
- **Die 3D-Ansicht entscheidet nichts.** Sie fragt ein- bis zweimal pro Sekunde `GET /api/kitchen/live` und schickt Änderungen ab. Sie ist
  zugleich der Probelauf für den Umstieg von Blazor auf einfaches JavaScript.
- **Three.js liegt im Repo** (`twin/lib`, Version 0.188.0, MIT), damit die Seite ohne Internet und ohne Build-Schritt läuft.
  Aktualisieren: `three.module.js`, `three.core.js` und `OrbitControls.js` aus dem npm-Paket `three` ersetzen.

## Grenzen

- Ein Job gleichzeitig, mit so vielen Töpfen, wie es Herde gibt. Zwei Töpfe für **ein** Rezept (Nudeln und Sauce getrennt) gehen noch nicht:
  Ein Maschinenrezept meint immer einen Topf. Bis dahin zwei Rezepte anlegen und beide in den Job nehmen.
- Beide Rezepte fangen gleich an. Dass sie auch gleichzeitig fertig werden, plant die Küche noch nicht.
- Der Stand eines laufenden Jobs liegt nur im Speicher. Startet die Api mitten im Kochen neu, schalten die Geräte ab, und der Job
  muss von Hand beendet werden.
- Das Band ist eine gerade Strecke. Eine Küche über Eck bräuchte ein zweites und eine Übergabe dazwischen.
- Der Simulator spielt das Verhalten eines ESP32 nach, nicht sein Programm. Eigene Firmware testet man damit von außen: Sie muss auf
  dieselben Nachrichten genauso antworten.
- Volle Töpfe leert ein Mensch. Auch Rührer, Band und Ausgabe werden schmutzig, das kennt die Küche noch nicht.
- Vorausgeholt wird immer nur die nächste Zutat. Braucht ein Schritt zwei Dosen hintereinander, fährt die zweite erst los, wenn die erste leer ist.
- Was in einer Dose noch klebt, wird nicht gewogen. Die Küche glaubt, dass alles im Topf gelandet ist.
- Der Simulator weiß nicht, was jemand von Hand in den Topf gibt. Fast alles zählt für ihn als Wasser, verdampft wird nichts.
- Füllstand im Dosierer, Inhalt der Schränke und Bestand im Lager sind verschiedene Zahlen. Auffüllen bucht nichts um.
- Die Werte (Leistung, Dosiertempo) sind geschätzt, nicht gemessen. Mit echten Geräten in `Simulator/Model` anpassen.
