import React, { useState, useEffect } from 'react';
import YouTubePlayer from './YouTubePlayer';
// import MapWithGeolocation from './MapWithGeolocation';
import UseLocationTest from './GeolocationTest';
import LeafletMap from './LeafletMap';
// import GridLayer from './GridLayer';
import './App.css';
import useTileCounts from './useTileCounts';




const API_BASE = 'http://localhost:5205';
// const API_BASE = 'http://192.168.1.12:5205';

// const currentSong = queue[currentIdx];

function App() {
  // definicja STANÓW
  const [queue, setQueue] = useState([]);
  const [currentIdx, setCurrentIdx] = useState(0);
  // const [text, setText] = useState("");

  // const [tileId, setTileId] = useState('53_09'); // póki co używam domyslnie 53_10 !!!
  const [tileId, setTileId] = useState('');
  const [urlText, setUrlText] = useState('');
  const [statusMsg, setStatusMsg] = useState('');

    // liczniki piosenek na kafelkach (pobierane paczkami i cache'owane)
  const { counts, requestForCells, setCount } = useTileCounts(API_BASE);



  // które panele są wysunięte
  const [rightOpen, setRightOpen] = useState(false); // info o kafelku
  const [leftOpen, setLeftOpen] = useState(false);

  const [tileBounds, setTileBounds] = useState(null);

  const [rankingOpen, setRankingOpen] = useState(false);
  const [rankingScope, setRankingScope] = useState({ type: 'country', code: 'PL', name: 'Polska' });
  const [rankingSongs, setRankingSongs] = useState([]);
  const [rankingLoading, setRankingLoading] = useState(false);

  const [compareMode, setCompareMode] = useState(false);
  const [compareTypeA, setCompareTypeA] = useState('region'); // 'country' | 'region'
  const [compareCodeA, setCompareCodeA] = useState('PL-KP');
  const [compareTypeB, setCompareTypeB] = useState('country'); // 'country' | 'region'
  const [compareCodeB, setCompareCodeB] = useState('DE');
  const [comparedSongs, setComparedSongs] = useState([]);
  const [compareLoading, setCompareLoading] = useState(false);

  const fetchRanking = async ({ type, code, name }) => {
    const isWorld = type === 'world';
    const cleanCode = isWorld ? 'WORLD' : (code || '').trim().toUpperCase();
    if (!cleanCode) return;

    setLeftOpen(false); // żeby lewy panel dodawania nie zasłaniał rankingu
    setRankingScope({ type, code: cleanCode, name: name || cleanCode });
    setRankingOpen(true);
    setRankingLoading(true);

    try {
      let path;
      if (isWorld){
        path = '/api/rankings/world';
      }
      else if (type === 'country') {
        path = `/api/rankings/country/${encodeURIComponent(cleanCode)}`;
      }
      else if (type === 'region') {
        path = `/api/rankings/region/${encodeURIComponent(cleanCode)}`;
      } 
      else {
        throw new Error(`Nieznany typ rankingu: ${type}`);
      }

      const res = await fetch(`${API_BASE}${path}`);
      if (!res.ok) throw new Error(`HTTP ${res.status}`);
      const data = await res.json();
      setRankingSongs(Array.isArray(data) ? data : []);
    } catch (err) {
      console.error(err);
      setRankingSongs([]);
      setStatusMsg(`Błąd pobierania rankingu dla ${isWorld ? 'świata' : cleanCode}`);
    } finally {
      setRankingLoading(false);
    }
  };

  const fetchComparison = async (
    tA = compareTypeA,
    rawA = compareCodeA,
    tB = compareTypeB,
    rawB = compareCodeB
  ) => {
    const a = (rawA || '').trim().toUpperCase();
    const b = (rawB || '').trim().toUpperCase();

    if (!a || !b) {
      setStatusMsg('Podaj oba kody do porównania');
      return;
    }
    if (tA === tB && a === b) {
      setStatusMsg('Wybierz dwa różne obszary');
      return;
    }

    setLeftOpen(false);
    setRankingOpen(false);
    setCompareMode(true);
    setCompareLoading(true);

    try {
      const path = `/api/rankings/compare/${tA}/${encodeURIComponent(a)}/${tB}/${encodeURIComponent(b)}`;
      const res = await fetch(`${API_BASE}${path}`);
      if (!res.ok) throw new Error(`HTTP ${res.status}`);
      const data = await res.json();
      setComparedSongs(Array.isArray(data) ? data : []);
    } catch (err) {
      console.error(err);
      setComparedSongs([]);
      setStatusMsg(`Błąd porównania ${a} vs ${b}`);
    } finally {
      setCompareLoading(false);
    }
  };


  // POBIERANIE PIOSENEK Z C# DLA DANEGO KOORDYNATU
  const loadQueueForTile = async (coords) => {
    if (!coords || !coords.trim()) return;
    setStatusMsg('Ładowanie z serwera...');
    try {
      // wywołuje endpoint: GET /api/queue/{tileId}
      //encodeURIComponent - by url nie mial specjalnych znaków (np. spacji)
      const response = await fetch(`${API_BASE}/api/queue/${encodeURIComponent(coords)}`);
      if (!response.ok) throw new Error('Błąd pobierania');

      const data = await response.json(); // pobiera tablicę obiektów SongDto { videoId, title }
      setQueue(data);
      setCount(coords, data.length); // od razu zaktualizuj kolor kafelka
      
      setCurrentIdx(0);
      setStatusMsg(`Załadowano ${data.length} piosenek dla koordynatu ${coords}`);
    } catch (err) {
      setStatusMsg('Nie udało się połączyć z backendem C# (dotnet run?/docker?)');
    }
  };

  const addSongToTile = async () => {
    const trimmedUrl = urlText.trim();
    const trimmedTile = String(tileId ?? '').trim();

    if (!trimmedUrl) {
      setStatusMsg('Wklej link do piosenki');
      return;
    }
    if (!trimmedTile) {
      setStatusMsg('Wybierz kafelek (brak tileId)');
      return;
    }

    // 11-znakowe ID z linku (też z youtube.com/shorts/ i watch?v=)
    const match = trimmedUrl.match(
      /(?:v=|youtu\.be\/|embed\/|shorts\/)([a-zA-Z0-9_-]{11})/
    );
    const videoId = match ? match[1] : trimmedUrl;

    // jeśli to raczej nie ID - nie wysyłaj śmieci do bazy
    if (!/^[a-zA-Z0-9_-]{11}$/.test(videoId)) {
      setStatusMsg('Nieprawidłowy link lub ID filmu');
      return;
    }

    setStatusMsg('Pobieranie tytułu i zapisywanie...');

    try {
      // 1. Próba pobrania prawdziwego tytułu przez oEmbed API YouTube
      let songTitle = `Piosenka (${videoId})`;
      try {
        const oEmbedRes = await fetch(`https://www.youtube.com/oembed?url=https://www.youtube.com/watch?v=${videoId}&format=json`);
        if (oEmbedRes.ok) {
          const oEmbedData = await oEmbedRes.json();
          if (oEmbedData.title) {
            songTitle = oEmbedData.title;
          }
        }
      } catch (embedErr) {
        console.warn('Nie udało się pobrać tytułu przez oEmbed, użyto domyślnego', embedErr);
      }

      // 2. Wysłanie danych do Twojego backendu C#
      const url = `${API_BASE}/api/queue/${encodeURIComponent(trimmedTile)}`;
      const payload = {
        videoId,
        title: songTitle, // Tutaj trafia już prawdziwy tytuł (lub fallback)
      };

      console.log('POST', url, payload); // podgląd w DevTools -> Console

      const response = await fetch(url, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(payload),
      });

      if (!response.ok) {
        // Odpowiedź błędu nie musi być JSONem - może być zwykłym tekstem
        const raw = await response.text();
        let message = raw;
        try {
          const parsed = JSON.parse(raw);
          message = parsed.message || parsed.title || raw;
        } catch { /* zostaje surowy tekst */ }

        console.error('Błąd API:', response.status, raw);
        setStatusMsg(`Błąd ${response.status}: ${message || 'Nie dodano'}`);
        return;
      }

      setUrlText('');
      await loadQueueForTile(trimmedTile);
      setStatusMsg('Dodano do kolejki ✓');
    } catch (err) {
    console.error('Błąd fetch:', err);
    setStatusMsg(`Błąd połączenia: ${err.message}`);
  }};


  // USUWANIE PIOSENKI Z C#
  const removeSongFromTile = async (videoId) => {
    try {
      // Wysyłamy DELETE /api/queue/{tileId}/{videoId}
      await fetch(`${API_BASE}/api/queue/${encodeURIComponent(tileId)}/${encodeURIComponent(videoId)}`, {
        method: 'DELETE'
      });
      await loadQueueForTile(tileId);
    } catch (err) {
      setStatusMsg('Błąd podczas usuwania');
    }
  };

  const handleVideoEnded = () => {
    setCurrentIdx((prevIdx) => {
      if (prevIdx + 1 < queue.length) {
        return prevIdx + 1;
      }
      return prevIdx; // lub "return 0;", by kolejka wrocila na poczatek
    });
  };

  const handleSelectTile1 = (id) => {
    setTileId(id);
    loadQueueForTile(id);
    setRightOpen(true);
  };

  const handleBounds = (element) => {
    const bounds =
    typeof element === 'object' && element !== null
      ? (element.bounds ?? null)
      : null;
    setTileBounds(bounds);
  }

    const handleSelectTile = (elements) => {
      const id =
      typeof elements === 'object' && elements !== null
      ? elements.id
      : elements;
    handleSelectTile1(id);
    handleBounds(elements);
  };

  const activeVideoId = typeof queue[currentIdx] === 'object' && queue[currentIdx] !== null
  ? queue[currentIdx].videoId
  : queue[currentIdx];

  const openLeftPanel = () => setLeftOpen(true);


  // ładuje kolejkę na starcie aplikacji
  useEffect(() => {
    if (tileId && tileId.trim()) {
      loadQueueForTile(tileId);
    }
  }, [tileId]);

  //wygląd strony //////////////////////////////////////////////////////////////////////////////////////////////

  return (
    <div className="app">
      {/* MAPA NA CAŁY EKRAN */}
      <div className="map-layer">
        <LeafletMap
          onSelectTile={handleSelectTile}
          onSelectRegion={fetchRanking}
          tileCounts={counts}
          onCellsVisible={requestForCells}
          onOpenLeftPanel={openLeftPanel}
        />
      </div>
      {/* PASEK PRZYCISKÓW Z LEWEJ */}
        <div className="rail">
          <button
            className={leftOpen ? 'active' : ''}
            onClick={() => {
              setRankingOpen(false);
              setLeftOpen((v) => !v);
            }}
            title="Dodaj piosenkę"
          >
            ➕
          </button>
          <button
            className={rankingOpen && rankingScope.type === 'world' ? 'active' : ''}
            onClick={() => fetchRanking({ type: 'world', name: 'Świat' })}
            title="Ranking świata"
          >
            🌍
          </button>
          <button
            className={rankingOpen && rankingScope.type === 'country' ? 'active' : ''}
            onClick={() => fetchRanking({ type: 'country', code: 'PL', name: 'Polska' })}
            title="Ranking państw"
          >
            🗾
          </button>
          <button
            className={rankingOpen && rankingScope.type === 'region' ? 'active' : ''}
            onClick={() => fetchRanking({ type: 'region', code: 'PL-KP', name: 'Kujawsko-Pomorskie' })}
            title="Ranking województw / regionów"
          >
            🏡
          </button>
          <button
            className={compareMode ? 'active' : ''}
            onClick={() => {
              if (compareMode) {
                setCompareMode(false);
              } else {
                fetchComparison(compareTypeA, compareCodeA, compareTypeB, compareCodeB);
              }
            }}
            title="Porównaj dwa kraje lub regiony"
          >
            ⚖️
          </button>
          <button
            className={rightOpen ? 'active' : ''}
            onClick={() => setRightOpen((v) => !v)}
            title="Info o kafelku"
          >
            🎵
          </button>
        </div>

        <aside className={`panel panel-left ${rankingOpen ? 'open' : ''}`}>
          <div className="panel-header">
            <h3>
              {rankingScope.type === 'country' ? '🌍 Kraj' : rankingScope.type === 'region' ? '🗺️ Region' : '🌍 Świat'}
              {/* : {rankingScope.name} ({rankingScope.code}) */}
            </h3>
            <button className="close" onClick={() => setRankingOpen(false)}>✕</button>
          </div>

          <div className="row">
            <input
              type="text"
              value={rankingScope.code}
              onChange={(e) =>
                setRankingScope((prev) => ({ ...prev, code: e.target.value.toUpperCase(), name: e.target.value.toUpperCase() }))
              }
              placeholder={rankingScope.type === 'country' ? 'np. PL, DE' : rankingScope.type === 'region' ? 'np. PL-KP, PL-MZ' : 'np. WORLD'}
            />
            <button onClick={() => fetchRanking(rankingScope)}>Szukaj</button>
          </div>

          {rankingLoading ? (
            <p className="muted">Ładowanie rankingu...</p>
          ) : rankingSongs.length === 0 ? (
            <p className="muted">Brak piosenek w tym obszarze.</p>
          ) : (
            <ul className="song-list">
              {rankingSongs.map((item, idx) => {
                const vid = item.videoId ?? item.VideoId;
                const title = item.title ?? item.Title ?? vid;
                const count = item.count ?? item.Count ?? 0;

                return (
                  <li key={`${vid}-${idx}`}>
                    <span
                      className="song-title"
                      onClick={() => {
                        setQueue([{ videoId: vid, title }]);
                        setCurrentIdx(0);
                      }}
                    >
                      #{idx + 1} {title}
                    </span>
                    <span className="muted"> ({count})</span>
                  </li>
                );
              })}
            </ul>
          )}
        </aside>

        {/* LEWY PANEL: dodawanie */}
        <aside className={`panel panel-left ${leftOpen ? 'open' : ''}`}>
          <div className="panel-header">
            <h3>Dodaj piosenkę</h3>
            <button className="close" onClick={() => setLeftOpen(false)}>✕</button>
          </div>

          <label>Koordynat kafla</label>
          <div className="row">
            {/* <text
              type="text"
              value={tileId}
              onChange={(e) => setTileId(e.target.value)}
              placeholder="np. 53_10"
            />
            <button onClick={() => handleSelectTile(tileId)}>Wczytaj</button> */}
            <p>{tileId}</p>
          </div>

          <label>Link YouTube lub ID</label>
          <input
            type="text"
            value={urlText}
            onChange={(e) => setUrlText(e.target.value)}
            placeholder="Wklej link YouTube lub ID..."
          />
          <button className="primary" onClick={addSongToTile}>
            + Dodaj do koordynatu
          </button>
        </aside>

        {/* WYSUWANY PRAWY PANEL */}
        <aside className={`panel panel-right ${rightOpen ? 'open' : ''}`}>
          <div className="panel-header">
            <h3>Kafelek {tileId || '—'}</h3>
            <button className="close" onClick={() => setRightOpen(false)}>✕</button>
          </div>
  
          <p className="muted">Kolejka zawiera {queue.length} piosenek.</p>
          <div className="muted"><strong>Lewy dolny:</strong> {tileBounds?.[0][0].toFixed(4)}° N, {tileBounds?.[0][1].toFixed(4)}° E</div>
          <div className="muted"><strong>Prawy górny:</strong> {tileBounds?.[1][0].toFixed(4)}° N, {tileBounds?.[1][1].toFixed(4)}° E</div>
          <div className="muted"><strong>Środek:</strong> {((tileBounds?.[0][0] + tileBounds?.[1][0]) / 2).toFixed(4)}° N, {((tileBounds?.[0][1] + tileBounds?.[1][1]) / 2).toFixed(4)}° E</div>
  
          <ul className="song-list">
            {Array.isArray(queue) &&
              queue.map((song, index) => {
                const isObj = typeof song === 'object' && song !== null;
                const songTitle = isObj ? song.title || song.videoId : song;
                const songId = isObj ? song.videoId : song;
  
                return (
                  <li
                    key={songId || index}
                    className={index === currentIdx ? 'current' : ''}
                  >
                    <span className="song-title" onClick={() => setCurrentIdx(index)}>
                      {index === currentIdx ? '▶ ' : ''}
                      {songTitle}
                    </span>
                    <button onClick={() => removeSongFromTile(songId)}>✕</button>
                  </li>
                );
              })}
          </ul>
  
          <div className="geo">
            <UseLocationTest />
          </div>
        </aside>

        <aside className={`panel panel-left ${compareMode ? 'open' : ''}`}>
          <div className="panel-header">
            <h3>⚖️ {compareCodeA || '—'} vs {compareCodeB || '—'}</h3>
            <button className="close" onClick={() => setCompareMode(false)}>✕</button>
          </div>

          <label>Obszar A</label>
          <div className="row">
            <select
              value={compareTypeA}
              onChange={(e) => {
                const nextType = e.target.value;
                setCompareTypeA(nextType);
                setCompareCodeA(nextType === 'country' ? 'PL' : 'PL-KP');
              }}
            >
              <option value="country">Kraj</option>
              <option value="region">Region</option>
            </select>
            <input
              type="text"
              value={compareCodeA}
              onChange={(e) => setCompareCodeA(e.target.value.toUpperCase())}
              placeholder={compareTypeA === 'country' ? 'np. PL' : 'np. PL-KP'}
            />
          </div>

          <label>Obszar B</label>
          <div className="row">
            <select
              value={compareTypeB}
              onChange={(e) => {
                const nextType = e.target.value;
                setCompareTypeB(nextType);
                setCompareCodeB(nextType === 'country' ? 'DE' : 'PL-MZ');
              }}
            >
              <option value="country">Kraj</option>
              <option value="region">Region</option>
            </select>
            <input
              type="text"
              value={compareCodeB}
              onChange={(e) => setCompareCodeB(e.target.value.toUpperCase())}
              placeholder={compareTypeB === 'country' ? 'np. DE' : 'np. PL-MZ'}
            />
          </div>

          <button className="primary" onClick={() => fetchComparison()}>
            Porównaj
          </button>

          {compareLoading ? (
            <p className="muted">Obliczanie wspólnych hitów...</p>
          ) : comparedSongs.length === 0 ? (
            <p className="muted">Brak wspólnych piosenek dla tych obszarów.</p>
          ) : (
            <ul className="song-list">
              {comparedSongs.map((item, idx) => {
                const vid = item.videoId ?? item.VideoId;
                const title = item.title ?? item.Title ?? vid;
                const countA = item.countA ?? item.CountA ?? 0;
                const countB = item.countB ?? item.CountB ?? 0;
                const score = item.score ?? item.Score ?? 0;

                return (
                  <li key={`${vid}-${idx}`}>
                    <span
                      className="song-title"
                      onClick={() => {
                        setQueue([{ videoId: vid, title }]);
                        setCurrentIdx(0);
                      }}
                    >
                      #{idx + 1} {title}
                    </span>
                    <span className="muted">
                      {' '}({compareCodeA}: {countA} · {compareCodeB}: {countB} · {score}%)
                    </span>
                  </li>
                );
              })}
            </ul>
          )}
        </aside>
 
      {/* ODTWARZACZ YOUTUBE: prawy dolny róg */}
      <div className="player">
        <YouTubePlayer currentVideoId={activeVideoId} onEnded={handleVideoEnded} />
      </div>
 
      {statusMsg && <div className="status">{statusMsg}</div>}
    </div>
  );
}
 
export default App;
