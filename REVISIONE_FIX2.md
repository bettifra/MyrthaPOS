# MyrthaPOS Beta 0.9 FIX 2 – revisione architetturale e prestazioni

Base: Beta 0.9 con FIX 1 applicato. Destinazione: Windows x64, .NET 10, Word desktop. Nessuna nuova dipendenza.

## Aggiornamento
- Sostituire nella directory `MyrthaPOS` tutti i file presenti nello ZIP di aggiornamento, aggiungendo i sei nuovi file (`MainForm.*.cs` e `QuickDescriptionPreview.cs`). Il compilatore SDK include automaticamente i nuovi sorgenti.
- Aggiornare README.md e LEGGIMI.txt nella radice. Il workflow build.yml non è cambiato.
- Eseguire una nuova run su `main` dopo aver caricato tutti i file; non usare Re-run jobs per ricompilare un commit precedente.
- Usare una copia completa della cartella portable corrente. Sostituire i binari con quelli del nuovo artifact; conservare Template, Schede_lavorazione, Dati e POS_generati. Non caricare dati aziendali su GitHub.
- Il modello Word della Beta 0.9 non necessita di modifiche. I tre segnaposto descrittivi e i precedenti rimangono invariati.

## Modifiche funzionali
- Dialoghi testo/immagini con layout a righe, dimensionamento DPI, footer dedicato, focus e scrollbar. Dimensioni ricordate nella sessione. Didascalia sotto ogni anteprima. Formati 8/12/16 cm, coppie 16:9 / 4:3 / 1:1 conservati.
- Rich Edit: formattazione in un'unica operazione nativa per selezione; corretti i flag PARAFORMAT2 della numerazione e i rientri. Testo giustificato in Word; tentativo di giustificazione anche nell'editor. Elenchi importati normalizzati da Word con rientri e tabulazioni; collaudo visivo necessario.
- Subappalto: dichiarazione automatica, campo di testo semplice delle attività subappaltate, elenco imprese. Se nessun subappalto, il testo precedente è nascosto ed escluso dal Word (conservato nella bozza). Se parziale/totale, descrizione obbligatoria. I contenuti 0.9 preesistenti sono conservati fino alla modifica del nuovo campo; al primo edit vengono sostituiti da un unico testo semplice.
- Anteprima rapida: vista locale WinForms, senza Word, senza file temporanei, senza paginazione definitiva. Anteprima Word: documento reale generato su thread STA dedicato; la finestra principale rimane utilizzabile, una seconda generazione Word è bloccata fino al termine.

## Revisione prestazioni
- Clone esplicito del modello: copia completa di righe, dizionari e metadati; per le copie operative i payload delle immagini sono condivisi in sola lettura. La copia profonda di default continua a rendere autonomi anche i byte. Eliminato il round-trip JSON dall'editing e dalla creazione delle copie operative.
- Autosalvataggio della bozza: snapshot acquisito sul thread UI e scrittura JSON su un unico task; numero di modifica per non dichiarare salvate modifiche successive. Salvataggi espliciti attendono la scrittura pendente. Scrittura atomica con file temporaneo già prevista. Catalogo e snapshot UI restano sincroni.
- JSON compatto, senza cambio di schema. JPEG e PNG con orientamento normale conservati senza ricodifica; immagini preesistenti non vengono ricompresse. Normalizzazione EXIF necessaria e immagini dagli appunti continuano a usare PNG. Miniature per il rendering UI; immagini Word singole conservano la risoluzione. I riquadri affiancati sono renderizzati proporzionalmente come in Beta 0.9.
- Word: si evita l'apertura separata di ogni scheda DOCX; il titolo viene recuperato dalla prima riga del contenuto inserito. Ricerca delle label limitata alle story in cui compaiono, ricerca diretta delle frasi da formattare, parsing XML del template una sola volta per controllo, ScreenUpdating disabilitato, secondo aggiornamento indice limitato ai numeri di pagina. Validazione finale, indice e controlli di integrità restano attivi.
- Tabelle: autosizing delle righe visibili, sospensione del layout durante caricamento, riduzione delle ricerche ripetute nei cataloghi e nelle rubriche, aggiornamento unico dello storico durante il filtro archivio.
- Organizzazione: `Program.cs` conserva avvio, struttura della finestra e componenti UI; `MainForm.Site.cs`, `MainForm.Tables.cs`, `MainForm.Persistence.cs`, `MainForm.Roles.cs`, `MainForm.Generation.cs` isolano le responsabilità; `QuickDescriptionPreview.cs` isola il renderer locale. Non è una riscrittura completa.

## Test e limiti
Nuovi casi automatici: equivalenza clone e JSON, indipendenza metadati, conservazione JPEG, dimensione miniature, subappalto obbligatorio e nessun subappalto. SelfTests registra anche una misura comparativa di 5 copie da 4 MiB (round-trip JSON contro copia leggera) senza imporre una soglia di velocità dipendente dall'hardware. Il runner GitHub deve eseguirli.

Controlli effettuati nel container: confronto dei file, bilanciamento lessicale delle parentesi nei sorgenti, verifica delle chiavi e delle label, integrità ZIP. Non è disponibile un compilatore .NET né Word desktop: non dichiarare compilazione o collaudo COM superati. Non sono stati misurati tempi reali dell'applicazione. Le immagini restano nel JSON Base64 per compatibilità; separazione fisica e deduplicazione a livello di archivio rimangono possibili evoluzioni. Il layout DPI, i bullet Word, il documento completo e il recupero dei dati vanno verificati in Windows.
