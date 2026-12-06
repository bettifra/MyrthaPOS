# Myrtha POS — Beta 0.6

Progetto separato da PoolPOS: porting del generatore Excel interno su applicazione Windows portable C#/.NET 10, Windows Forms. Riproduce gli otto fogli originali e usa Microsoft Word desktop attraverso COM, come il VBA originale. Non richiede Excel durante l'utilizzo.

- `Model.cs`: archivio locale, importazione Open XML degli otto fogli Excel, percorsi relativi.
- `Program.cs`: interfaccia a schede, selezioni, rubriche, salvataggio e controlli.
- `WordEngine.cs`: sostituzione segnaposto, righe e tabelle dinamiche, elenchi, inserimento schede, formattazione e sommario.
- `.github/workflows/build.yml`: compilazione Windows x64 self-contained e pacchetto portable.

I sorgenti non contengono il workbook, i modelli o le schede aziendali. Copiarli esclusivamente nel pacchetto locale autorizzato. Vedi `LEGGIMI.txt`.

Stato: codice non compilato in questo ambiente; motore COM da verificare in Word desktop. Non usare il risultato come POS definitivo senza verifica.

Novita 0.3: riquadri e pulsanti arrotondati, navigazione con larghezza misurata e ritorno a capo, footer fisso, cinque sezioni anagrafica, griglie senza intestazione di riga, maiuscole per sostanza e produttore, selezione dinamica da 0 a 9 subappaltatori. WordEngine: verifica del numero e delle selezioni, composizione gia dinamica. L'importazione dal vecchio Excel mantiene i quattro slot originali. Menu contestuale per eliminare righe.

Novita 0.4: navigazione operativa separata dalle rubriche, pulsanti piu alti, riquadri anagrafici con controlli nativi centrati verticalmente, cinque sezioni con CSP/CSE insieme, griglie con carattere 12 pt e altezza minima adattabile, footer fisso. Conservata la correzione WFO1000 della 0.3. Model.cs e WordEngine.cs invariati.

Novita 0.5: cambio scheda senza scrittura su USB e senza aggiornamento integrale delle rubriche; aggiornamento mirato solo dopo modifiche; autosalvataggio differito dopo una pausa, ridimensionamento stabile delle righe (FIX 1). Pulsante Logo: PNG/JPG/JPEG, anteprima, sostituzione/rimozione e salvataggio locale Dati/logo.png; area massima 320 x 110 px, proporzioni preservate, nessuna modifica al Word.

Novità Beta 0.6 (base 0.5 FIX 2): intestazione dinamica del cantiere, cinque schede informative con conteggi effettivi, sezioni richiudibili (inizialmente aperte), campi brevi affiancati, effetto hover. Logo locale e allineamento conservati. Modello dati e WordEngine invariati. Il ridimensionamento delle griglie mantiene la modalità stabile del FIX 1. Verificare in Windows compilazione, layout e contatori; non collaudato in questo ambiente.
