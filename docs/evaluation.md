# Auswertung

2000 simulierte Fälle, 250 je Klasse, Seed 7. Erzeugt mit `python -m fault_agent.evaluation`.

> Simulator und Diagnosemodell beruhen auf denselben fachlichen Annahmen über Fehlerbilder. Die Zahlen zeigen, dass das Verfahren bei Rauschen, schwachen Fehlern und irreführenden Meldungen funktioniert. Sie sagen nichts über die Trefferquote an echten Maschinen aus.

## Vergleich

| Verfahren | Richtig | Falsch | Nicht eindeutig | Geprüfte Signale |
|---|---:|---:|---:|---:|
| Agent (Informationsgewinn) | 88.6 % | 4.5 % | 6.9 % | 4.27 von 7 |
| Alle Signale prüfen | 88.6 % | 4.3 % | 7.1 % | 7.00 von 7 |
| Nur Störungstext | 47.2 % | 52.8 % | – | 0 |

## Nach Fehlerstärke

| Stärke | Fälle | Richtig |
|---|---:|---:|
| 0.15 bis 0.40 | 367 | 62.7 % |
| 0.40 bis 0.70 | 517 | 95.6 % |
| 0.70 bis 1.20 | 866 | 99.2 % |

## Nach Fehlerklasse

| Klasse | Richtig | Häufigste Verwechslung |
|---|---:|---|
| Kein Fehler in den Messdaten erkennbar | 75.6 % | – |
| Lagerverschleiß | 90.4 % | Kein Fehler in den Messdaten erkennbar (6×) |
| Ausfall der Schmierung | 90.8 % | Kein Fehler in den Messdaten erkennbar (6×) |
| Leckage im Hydrauliksystem | 93.2 % | Kein Fehler in den Messdaten erkennbar (13×) |
| Kavitation der Hydraulikpumpe | 73.6 % | Kein Fehler in den Messdaten erkennbar (42×) |
| Mechanische Überlast des Antriebs | 92.8 % | Kein Fehler in den Messdaten erkennbar (9×) |
| Ausfall der Ölkühlung | 98.4 % | Kein Fehler in den Messdaten erkennbar (4×) |
| Defekter Schwingungssensor | 94.0 % | Kein Fehler in den Messdaten erkennbar (9×) |

## Kalibrierung

Eine angegebene Sicherheit von 90 % sollte in etwa 90 % der Fälle stimmen.

| Angegebene Sicherheit | Fälle | Tatsächlich richtig |
|---|---:|---:|
| 70% bis 90% | 375 | 76.3 % |
| 90% bis 97% | 284 | 100.0 % |
| 97% bis 100% | 1203 | 99.9 % |
