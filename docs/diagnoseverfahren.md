# Diagnoseverfahren

Der Agent führt eine Wahrscheinlichkeit für jede der acht Klassen (sieben Fehler und „kein Fehler“). Jede Messung verändert sie. Dieses Dokument rechnet den ersten Schritt für `PRESS-07` mit der Meldung „Ungewöhnliche Vibration am Hauptlager“ nach.

## 1. Ausgangslage aus der Meldung

Eine BM25-Suche vergleicht die Meldung mit der Wissensbasis. Das Ergebnis geht zu 40 % ein, 60 % bleiben gleich verteilt. Eine falsche Meldung kann damit nie eine Ursache ausschließen.

| Klasse | Wahrscheinlichkeit |
|---|---:|
| Lagerverschleiß | 0,361 |
| Defekter Schwingungssensor | 0,133 |
| Ausfall der Schmierung | 0,130 |
| Alle fünf übrigen | je 0,075 |

Die Unsicherheit (Entropie) beträgt 2,70 Bit.

## 2. Welche Messung hilft am meisten?

Für jedes Signal berechnet der Agent, um wie viel Bit die Unsicherheit im Mittel sinkt:

```text
Gewinn(Signal) = H(Hypothesen) − Σ P(Zustand) · H(Hypothesen | Zustand)
```

| Signal | Erwarteter Gewinn |
|---|---:|
| **Schwinggeschwindigkeit** | **0,778** |
| Lagertemperatur | 0,546 |
| Zykluszeit | 0,452 |
| Motorstrom | 0,430 |
| Hydraulikdruck | 0,427 |
| Schmierstoffdurchfluss | 0,324 |
| Öltemperatur | 0,216 |

## 3. Messung bewerten

Verglichen wird das letzte Drittel des Störungszeitraums mit dem gleich langen Zeitraum davor.

- **Niveau:** Median, damit einzelne Ausreißer nichts ändern.
- **Rauschen:** Median der Unterschiede aufeinanderfolgender Werte. Ein langsamer Anstieg zählt so nicht als Rauschen.
- **Untergrenze:** Das typische Rauschen des Signals. Sensoren mit grober Auflösung wiederholen oft denselben Wert. Ohne Untergrenze wäre ihr Rauschen null und jeder kleine Sprung ein Fehler.

Ab drei Rauschbreiten Abstand gilt ein Signal als erhöht oder zu niedrig, ab 2,2-fachem Rauschen als schwankend, ohne jede Änderung als eingefroren.

## 4. Hypothesen anpassen

Die Schwinggeschwindigkeit ist erhöht. Nach Bayes wird jede Wahrscheinlichkeit damit multipliziert, wie gut die Beobachtung zur Klasse passt:

| Klasse | Vorher | Passung | Produkt | Nachher |
|---|---:|---:|---:|---:|
| Lagerverschleiß | 0,361 | 0,80 | 0,289 | **0,626** |
| Ausfall der Schmierung | 0,130 | 0,80 | 0,104 | 0,226 |
| Kavitation der Pumpe | 0,075 | 0,80 | 0,060 | 0,130 |
| Defekter Schwingungssensor | 0,133 | 0,017 | 0,002 | 0,005 |
| Die übrigen vier | je 0,075 | 0,02 | je 0,002 | je 0,003 |

Die Unsicherheit sinkt von 2,70 auf 1,43 Bit.

## 5. Aufhören

Schluss ist, wenn eine Hypothese 97 % erreicht, keine Messung mehr 0,02 Bit bringt oder alle Signale geprüft sind. Unter 70 % lautet das Ergebnis „nicht eindeutig“.

## Warum kein trainiertes Modell?

Für echte Fehlerfälle gibt es selten genug gekennzeichnete Daten. Das Verfahren kommt ohne Training aus, und jeder Schritt lässt sich nachrechnen. Der Preis dafür: Die Merkmale müssen fachlich stimmen. Was passiert, wenn sie es nicht tun, zeigt die [Auswertung](evaluation.md).
