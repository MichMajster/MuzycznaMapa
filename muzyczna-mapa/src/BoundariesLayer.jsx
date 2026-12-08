import React, { useState, useEffect, useCallback, useMemo } from 'react';
import { GeoJSON, useMap, useMapEvents } from 'react-leaflet';
import L from 'leaflet';

const COUNTRIES_GEO_URL = '/geo/countries.geojson';
// Zmień na dokładną nazwę pliku w public/geo/, np. '/geo/admin1.geojson' lub '/geo/ne_10m_admin_1_states_provinces.geojson'
const REGIONS_GEO_URL = '/geo/ne_10m_admin_1_states_provinces.geojson';

const COUNTRY_MAX_ZOOM = 6;  // zoom 0..8 -> państwa
const REGION_MAX_ZOOM = 13;  // zoom 9..13 -> województwa / regiony (od 14 wchodzi GridLayer)

const COUNTRY_STYLE = {
  color: '#f59e0b',
  weight: 2,
  fillColor: '#f59e0b',
  fillOpacity: 0.06,
};

const REGION_STYLE = {
  color: '#3b82f6',
  weight: 1.5,
  fillColor: '#3b82f6',
  fillOpacity: 0.08,
};

function pickProp(props, keys) {
  for (const key of keys) {
    const val = props?.[key];
    if (val !== undefined && val !== null) {
      const str = String(val).trim();
      if (str !== '' && str !== '-99') return str;
    }
  }
  return null;
}

export default function BoundariesLayer({ onSelectRegion }) {
  const map = useMap();
  const [currentZoom, setCurrentZoom] = useState(() => map.getZoom());
  const [countriesData, setCountriesData] = useState(null);
  const [regionsData, setRegionsData] = useState(null);

  useMapEvents({
    zoomend: () => setCurrentZoom(map.getZoom()),
  });

  useEffect(() => {
    let active = true;

    const loadJson = async (url, setter) => {
      try {
        const res = await fetch(url);
        if (!res.ok) {
          console.warn(`Nie udało się pobrać ${url} (HTTP ${res.status})`);
          return;
        }
        const json = await res.json();
        if (active) setter(json);
      } catch (err) {
        console.warn(`Błąd wczytywania ${url}:`, err);
      }
    };

    loadJson(COUNTRIES_GEO_URL, setCountriesData);
    loadJson(REGIONS_GEO_URL, setRegionsData);

    return () => {
      active = false;
    };
  }, []);

  const mode = useMemo(() => {
    if (currentZoom <= COUNTRY_MAX_ZOOM) return 'country';
    if (currentZoom <= REGION_MAX_ZOOM) return 'region';
    return 'none';
  }, [currentZoom]);

  const onEachCountry = useCallback(
    (feature, layer) => {
      const p = feature?.properties || {};
      const code = (
        pickProp(p, ['iso_a2', 'ISO_A2', 'iso_a2_eh', 'ISO_A2_EH', 'adm0_a3', 'ADM0_A3', 'code']) || ''
      ).toUpperCase();
      const name = pickProp(p, ['admin', 'ADMIN', 'name', 'NAME', 'name_en', 'NAME_EN']) || code;

      if (name) {
        layer.bindTooltip(`${name}${code ? ` (${code})` : ''}`, { sticky: true });
      }

      layer.on({
        mouseover: (e) => e.target.setStyle({ fillOpacity: 0.24, weight: 3 }),
        mouseout: (e) => e.target.setStyle(COUNTRY_STYLE),
        click: (e) => {
          L.DomEvent.stopPropagation(e);
          if (code) {
            onSelectRegion?.({ type: 'country', code, name });
          }
        },
      });
    },
    [onSelectRegion]
  );

  const onEachRegion = useCallback(
    (feature, layer) => {
      const p = feature?.properties || {};
      const code = (
        pickProp(p, ['iso_3166_2', 'ISO_3166_2', 'code_hasc', 'CODE_HASC', 'postal', 'POSTAL']) || ''
      ).toUpperCase();
      const name = pickProp(p, ['name', 'NAME', 'name_en', 'NAME_EN', 'gn_name']) || code;
      const country = pickProp(p, ['admin', 'ADMIN', 'iso_a2', 'ISO_A2']) || '';

      if (name || code) {
        layer.bindTooltip(
          `${name}${code ? ` (${code})` : ''}${country ? ` — ${country}` : ''}`,
          { sticky: true }
        );
      }

      layer.on({
        mouseover: (e) => e.target.setStyle({ fillOpacity: 0.26, weight: 2.5 }),
        mouseout: (e) => e.target.setStyle(REGION_STYLE),
        click: (e) => {
          L.DomEvent.stopPropagation(e);
          if (code) {
            onSelectRegion?.({ type: 'region', code, name });
          } else {
            console.warn('Region nie ma kodu iso_3166_2 / code_hasc:', p);
          }
        },
      });
    },
    [onSelectRegion]
  );

  if (mode === 'country' && countriesData) {
    return (
      <GeoJSON
        key="boundaries-countries"
        data={countriesData}
        style={COUNTRY_STYLE}
        onEachFeature={onEachCountry}
      />
    );
  }

  if (mode === 'region' && regionsData) {
    return (
      <GeoJSON
        key="boundaries-regions"
        data={regionsData}
        style={REGION_STYLE}
        onEachFeature={onEachRegion}
      />
    );
  }

  return null;
}