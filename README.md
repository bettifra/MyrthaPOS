# MyrthaPOS — Beta 0.8 | Professional UI

Applicazione Windows portable C#/.NET 10 per la generazione del POS con Microsoft Word desktop. Base: Beta 0.6 FIX 6 (layout adattabile, calendario, validazione, griglie, logo, riepiloghi).

## Aggiornamento

Sostituire `MyrthaPOS/Program.cs`, `Model.cs`, `WordEngine.cs`, `PosArchive.cs`, `MyrthaPOS.csproj`; aggiungere `MyrthaPOS/PersonnelRules.cs`, `UiTheme.cs`, `SelfTests.cs`; aggiornare `README.md`, `LEGGIMI.txt` e `.github/workflows/build.yml`. Nuova compilazione Actions sul branch main. Scaricare `MyrthaPOS-Beta-0.8-portable-win-x64`. Non caricare mai modelli o dati aziendali su GitHub.

## Archivio locale

- La prima generazione riuscita assegna al cantiere un identificativo permanente e una cartella numerata dentro POS_generati. Il nome della cartella resta invariato nelle revisioni successive, anche se cambia il nome del cantiere.
- Ogni revisione conserva Word, dati JSON (fotografia dei dati utilizzati e storico revisioni) e indice `cantiere.json`. La prima revisione proposta è 01, data odierna, descrizione Prima emissione. Sono ammessi numeri da 0 a 999999, normalizzati a minimo due cifre.
- Archivio POS: ricerca, elenco cantieri, Word dell'ultima o di una qualsiasi revisione, caricamento dei dati, apertura cartelle. Caricare una revisione propone il numero successivo alla più alta già registrata e la data odierna, con descrizione obbligatoria da compilare.
- Le revisioni si aggiungono soltanto dopo generazione riuscita; numeri duplicati o inferiori sono bloccati. Una cartella temporanea evita di esporre un POS incompleto. Non rimuovere o rinominare i file JSON a mano. In caso di interruzione fisica della USB durante la scrittura possono restare file non registrati: non eliminarli senza backup e verifica.
- `Dati/archivio.json` è la bozza corrente; `Dati/rubriche_generali.json` mantiene separati i cataloghi. Nel recupero si conservano i dati selezionati della revisione storica e si aggiungono le voci correnti non selezionate. Per le voci omonime già utilizzate prevale il valore storico. Le modifiche esplicite alle rubriche si propagano al catalogo. Il nuovo cantiere riparte dalle rubriche generali mantenendo le selezioni compatibili.
- I vecchi Word senza file dati restano accessibili dalla cartella POS_generati, ma non sono ricostruibili automaticamente. La Beta 0.7 non conserva ancora versioni dei DOCX delle schede, del modello o del logo: usare i documenti locali correnti e verificare ogni revisione. Modifiche manuali ai Word non vengono importate.

## Modello Word richiesto (solo locale)

In copertina sostituire `REV.01` con `REV.[[REV_NUM]]`. La data esistente resta `[[DATA]]`. `[[REV_DESC]]` può essere usato altrove per la descrizione corrente, se desiderato.

Nella tabella Revisioni del documento, lasciare intestazioni e otto righe dati (o altro numero di righe vuote). Nella prima riga dati: `Rev.[[STORICO_REV_NUM]]` | `[[STORICO_REV_DATA]]` | `[[STORICO_REV_DESC]]`. Tutte le successive righe devono essere vuote. Il motore ricostruisce lo storico in ordine crescente, conserva le righe libere e aggiunge righe quando occorre. Senza i segnaposto richiesti, la generazione si interrompe con un messaggio.

## Collaudo

Sorgenti non compilati in questo ambiente; la compilazione Windows e il comportamento COM Word devono essere verificati. Provare su copia della chiavetta con dati di test, generando revisioni 01, 02 e 03 e una sequenza oltre 08. Verificare che i Word precedenti e i rispettivi JSON restino invariati, che la tabella riporti le date e descrizioni corrette, che la copertina indichi la revisione corrente e che l'archivio recuperi le selezioni. Provare duplicato, interruzione per modello non conforme, cambio cantiere, ripristino bozza e aggiunta di un lavoratore tra le revisioni. Verificare il contenuto del POS prima dell'uso.

## Beta 0.8 — Professional UI

- Rubrica unica Personale aziendale (nome, telefono, email, azioni). DT e CC sono ruoli del POS, non rubriche separate. I recapiti sono collegati mediante identificativi stabili; il nome resta il dato stampato nel Word. Le omonimie sono distinguibili con i recapiti. Import Excel compatibile con gli otto fogli precedenti. In caso di discordanza dei recapiti durante migrazione il valore non vuoto incontrato per primo viene mantenuto e segnalato per verifica; gli originali restano nel backup/Excel. I titoli di cortesia iniziali (Arch., Sig., ecc.) sono rimossi durante la migrazione per evitare doppioni.
- Alla prima apertura su dati precedenti vengono create copie `Dati/archivio.json.beta07.bak` e `Dati/rubriche_generali.json.beta07.bak` se i file esistono. I file storici nelle cartelle POS_generati non vengono aggiornati. Non reimportare Excel per il solo aggiornamento software.
- Le sei mansioni e gli incarichi emergenze sono sincronizzati; la spunta emergenze non implica presenza. Un DT e un CC presenti al massimo, indipendentemente dall'incarico emergenze. La scelta in Cantiere assegna il ruolo e seleziona la presenza; la scelta in Lavoratori aggiorna l'anagrafica. Nuovo POS propone personale non presente e mansione Tecnico. Recupero revisione: i dati storici selezionati restano disponibili, e il catalogo aziendale non viene sovrascritto.
- Interfaccia: tema condiviso `UiTheme.cs`, tabelle 12 pt, selezione tenue, intestazioni fisse, colonne Mansione calcolate sulla voce più lunga, pannelli CSP/CSE e DT/CC affiancati quando lo spazio lo consente. Archivio POS con pulsanti adattivi, separatore e preferenze locali. Ricerca e filtro nei chimici; le operazioni globali Seleziona tutti/Deseleziona tutti riguardano anche i prodotti nascosti dal filtro. Lavorazioni: comandi Su/Giù, apertura file e aggiunta/eliminazione dal catalogo; l'eliminazione non cancella il DOCX originale.
- Verifica preventiva del modello DOCX: controlla i 51 segnaposto originali più REV_NUM e i tre STORICO_REV. REV_DESC resta facoltativo. Non sono necessarie nuove label per il personale. I controlli non certificano la conformità del POS. L'elenco degli addetti nel Word include soltanto chi risulta presente.
- Una nuova revisione non può essere datata prima dell'ultima archiviata. Se la data dell'ultima è nel futuro, viene proposta quella data, da verificare. Le revisioni esistenti non vengono corrette automaticamente.
- La compilazione GitHub esegue `--self-test` (dati sintetici, migrazione, mansioni, recapiti, recupero storico, JSON); il test non apre Word e non verifica il rendering WinForms. Non è stato eseguito in questo ambiente privo di .NET SDK.
- Da collaudare: DPI e dimensioni ridotte, layout affiancato, migrazione dei propri archivi, sincronizzazione in entrambe le direzioni, generazione di due revisioni. I riquadri di navigazione e le tabelle non sono stati testati graficamente in Windows. La persistenza delle larghezze personalizzate e la navigazione diretta al singolo campo da una checklist completa restano evoluzioni successive.

## Beta 0.9 — Document Editor (prima prova)

Base effettiva: Beta 0.8 FIX 3. Nuova scheda operativa Descrizione lavori, subito dopo Cantiere. Le tre intestazioni nell'app non riportano la numerazione Word. Aggiungere Testo (RTF con grassetto, corsivo, sottolineato, elenchi), Sottotitolo, Immagine, Due immagini, Interruzione pagina. Il nuovo blocco segue quello selezionato; Su/Giù ed Elimina agiscono sulla riga. Doppio clic o Modifica riaprono il blocco. Confermare il dialogo per salvare il contenuto nella bozza. Incollaggio del testo semplice: formattazione da applicare nell'editor. Immagini: da file, dagli appunti (pulsante o Ctrl+V quando lo slot è attivo), trascinamento; Più file crea immagini singole. Didascalia facoltativa e indipendente. Larghezze 8/12/16 cm, default 16 cm nella descrizione lavori e 12 cm nell'appalto. Coppie 16:9 / 4:3 (default) / 1:1, riquadri 7,5 cm con 1 cm di separazione, proporzioni preservate e sfondo bianco; Word usa tabella invisibile con una riga non divisibile. Dimensioni ridotte soltanto quando i margini o l'altezza utile lo richiedono. Il pulsante Anteprima Word crea un DOCX non archiviato in Dati/Anteprime, con il motore descrittivo e i margini del modello; non è il POS completo né contiene l'indice e le intestazioni originali. Può essere cancellato manualmente quando chiuso.

### Prima della prova: aggiornare localmente il modello Word

Fare copia di `Template/POS_Modello.docx` e conservare l'originale. Le tre nuove label devono essere in paragrafi normali autonomi, non in tabelle, titoli o caselle di testo; usare il carattere e corpo del testo descrittivo del modello (originale 11 pt). Conservare la numerazione e gli stili dei titoli originali. Rimuovere i testi, le immagini e le didascalie di esempio dei tre capitoli, non i titoli:

- 5. DESCRIZIONE DEI LAVORI: inserire `[[DESCRIZIONE_LAVORI]]` immediatamente sotto il titolo. Conservare, se desiderato, la sola interruzione di pagina prima del titolo successivo.
- 5.1 DESCRIZIONE DELLE LAVORAZIONI OGGETTO DELL’APPALTO: inserire `[[DESCRIZIONE_APPALTO]]` sotto il titolo. Conservare, se desiderato, la sola interruzione di pagina prima del titolo successivo.
- 5.2 SUBAPPALTO: inserire `[[DESCRIZIONE_SUBAPPALTO]]`, poi, in un altro paragrafo, mantenere `[[ELENCO_SUBAPPALTATORI]]`. Togliere anche la frase fissa “In particolare, interverranno le imprese:” (la crea il programma solo se necessaria). Non toccare il titolo 5.3 e la tabella con le label subappaltatori. Se nessuna impresa è prevista, la tabella viene rimossa e appare Non applicabile.

Le altre label (incluse revisione e storico) restano esattamente come nella Beta 0.8. Il controllo preventivo blocca generazione e anteprima descrittiva se i segnaposto descrittivi non sono nei rispettivi capitoli o se rimangono contenuti di esempio.

### Dati e collaudo

Il contenuto dei tre capitoli è specifico del cantiere, non del catalogo. I file immagini vengono incorporati come JPEG/PNG nel JSON (Base64) della bozza e di ciascuna revisione; nessun percorso esterno viene memorizzato. Ciò garantisce il recupero autonomo ma può aumentare dimensione e tempi di salvataggio, soprattutto con molte foto. Non caricare JSON, anteprime, immagini o Word aziendali su GitHub. I JSON storici 0.8 restano leggibili; i nuovi capitoli saranno vuoti e vanno compilati prima di generare una nuova revisione. Copia iniziale della bozza `archivio.json.beta08fix3.bak`. Nuovo POS: descrizioni vuote. I Word già emessi restano immutati. Il modello e le schede lavorazione originali non sono versionati, come nella Beta 0.8.

Validazione: testo obbligatorio nei primi due capitoli, modalità subappalto obbligatoria e coerente con imprese dichiarate, blocchi immagine completi; assenza di immagini solo avviso. I controlli 0.8 restano in vigore. Il POS viene generato soltanto a controlli superati. Non costituisce una certificazione del contenuto.

Collaudo iniziale consigliato su copia della chiavetta: 1) aggiornamento modello; 2) anteprima singola con testo giustificato e liste; 3) tre piscine con immagini singole 8/12/16 cm; 4) coppia orizzontale/verticale con didascalie, verificare margini e salto pagina; 5) subappalto nessuno/parziale/totale e conflitto con imprese; 6) generazione POS e verifica indice, nessun segnaposto residuo; 7) chiudere/riprendere la bozza, nuova revisione e recupero della precedente dopo aver spostato le foto originali. Compilazione Windows e automazione Word da verificare: non eseguite nel container. I nuovi test di dati, immagini, validazione e posizionamento label sono inclusi nella pipeline GitHub; non sostituiscono il collaudo COM e grafico.


## Beta 0.9 FIX 2 – prestazioni e revisione del codice

Vedere `REVISIONE_FIX2.md` per modifiche, aggiornamento e limiti di collaudo. Il formato dati e le label Word non cambiano.
