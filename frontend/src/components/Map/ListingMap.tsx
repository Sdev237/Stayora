import React, { useEffect, useRef } from 'react';
import {
  Map as MapLibreMap,
  Marker,
  LngLatBounds,
  NavigationControl,
  type StyleSpecification,
} from 'maplibre-gl';
import 'maplibre-gl/dist/maplibre-gl.css';
import { Listing } from '../../types';

interface ListingMapProps {
  listings: Listing[];
  selectedListingId?: string | null;
  onSelectListing: (listing: Listing) => void;
  onHoverListing?: (listingId: string | null) => void;
}

const VOYAGER_RASTER_STYLE: StyleSpecification = {
  version: 8,
  sources: {
    'voyager-tiles': {
      type: 'raster',
      tiles: [
        'https://a.basemaps.cartocdn.com/rastertiles/voyager/{z}/{x}/{y}@2x.png',
        'https://b.basemaps.cartocdn.com/rastertiles/voyager/{z}/{x}/{y}@2x.png',
        'https://c.basemaps.cartocdn.com/rastertiles/voyager/{z}/{x}/{y}@2x.png',
        'https://d.basemaps.cartocdn.com/rastertiles/voyager/{z}/{x}/{y}@2x.png',
      ],
      tileSize: 256,
      attribution: '© OpenStreetMap contributors © CARTO',
    },
  },
  layers: [
    {
      id: 'voyager-tiles-layer',
      type: 'raster',
      source: 'voyager-tiles',
      minzoom: 0,
      maxzoom: 19,
    },
  ],
};

const CARTO_VOYAGER_VECTOR_STYLE = 'https://basemaps.cartocdn.com/gl/voyager-gl-style/style.json';

interface MarkerEntry {
  marker: Marker;
  pill: HTMLDivElement;
  wrapper: HTMLDivElement;
}

export const ListingMap: React.FC<ListingMapProps> = ({
  listings,
  selectedListingId,
  onSelectListing,
  onHoverListing,
}) => {
  const mapContainer = useRef<HTMLDivElement>(null);
  const map = useRef<MapLibreMap | null>(null);
  const markersRef = useRef<Record<string, MarkerEntry>>({});
  const fallbackAppliedRef = useRef(false);

  useEffect(() => {
    if (!mapContainer.current) return;

    const validListings = listings.filter((l) => l.latitude && l.longitude);
    const defaultCenter: [number, number] =
      validListings.length > 0
        ? [validListings[0].longitude, validListings[0].latitude]
        : [2.3522, 48.8566];

    const instance = new MapLibreMap({
      container: mapContainer.current,
      style: CARTO_VOYAGER_VECTOR_STYLE,
      center: defaultCenter,
      zoom: validListings.length === 1 ? 12 : 2.2,
    });

    map.current = instance;
    instance.addControl(new NavigationControl({ showCompass: false }), 'bottom-right');

    instance.on('error', () => {
      if (!fallbackAppliedRef.current) {
        fallbackAppliedRef.current = true;
        instance.setStyle(VOYAGER_RASTER_STYLE);
      }
    });

    const resizeObserver = new ResizeObserver(() => {
      instance.resize();
    });
    resizeObserver.observe(mapContainer.current);

    return () => {
      resizeObserver.disconnect();
      instance.remove();
      map.current = null;
    };
  }, []);

  // Recreate markers and fit bounds only when the listings dataset changes
  useEffect(() => {
    const instance = map.current;
    if (!instance) return;

    Object.values(markersRef.current).forEach(({ marker }) => marker.remove());
    markersRef.current = {};

    const validListings = listings.filter((l) => l.latitude && l.longitude);
    if (validListings.length === 0) return;

    const bounds = new LngLatBounds();

    validListings.forEach((listing) => {
      const wrapper = document.createElement('div');
      wrapper.className = 'listing-price-marker';

      const pill = document.createElement('div');
      pill.style.backgroundColor = '#ffffff';
      pill.style.color = '#0f172a';
      pill.style.fontWeight = '700';
      pill.style.fontSize = '13px';
      pill.style.padding = '6px 12px';
      pill.style.borderRadius = '24px';
      pill.style.boxShadow = '0 2px 6px rgba(0,0,0,0.18)';
      pill.style.border = '1px solid rgba(0,0,0,0.10)';
      pill.style.cursor = 'pointer';
      pill.style.transition =
        'transform 0.15s ease, background-color 0.15s ease, color 0.15s ease, box-shadow 0.15s ease';
      pill.style.display = 'flex';
      pill.style.alignItems = 'center';
      pill.style.gap = '4px';
      pill.style.whiteSpace = 'nowrap';
      pill.textContent = `${listing.pricePerNight} $ CAD`;
      wrapper.appendChild(pill);

      wrapper.addEventListener('mouseenter', () => {
        onHoverListing?.(listing.id);
      });

      wrapper.addEventListener('mouseleave', () => {
        onHoverListing?.(null);
      });

      wrapper.addEventListener('click', (e) => {
        e.stopPropagation();
        onSelectListing(listing);
      });

      const marker = new Marker({ element: wrapper })
        .setLngLat([listing.longitude, listing.latitude])
        .addTo(instance);

      markersRef.current[listing.id] = { marker, pill, wrapper };
      bounds.extend([listing.longitude, listing.latitude]);
    });

    if (validListings.length > 1) {
      instance.fitBounds(bounds, { padding: 60, maxZoom: 12, duration: 800 });
    } else if (validListings.length === 1) {
      instance.flyTo({
        center: [validListings[0].longitude, validListings[0].latitude],
        zoom: 12,
        duration: 800,
      });
    }
  }, [listings]);

  // Update pill highlight styles on hover without recreating markers or re-fitting bounds
  useEffect(() => {
    Object.entries(markersRef.current).forEach(([id, { marker, pill }]) => {
      const isSelected = selectedListingId === id;
      const markerEl = marker.getElement();

      pill.style.backgroundColor = isSelected ? '#0891b2' : '#ffffff';
      pill.style.color = isSelected ? '#ffffff' : '#0f172a';
      pill.style.border = `1px solid ${isSelected ? '#0891b2' : 'rgba(0,0,0,0.10)'}`;
      pill.style.boxShadow = isSelected
        ? '0 4px 14px rgba(8,145,178,0.45)'
        : '0 2px 6px rgba(0,0,0,0.18)';
      pill.style.transform = isSelected ? 'scale(1.1)' : 'scale(1.0)';
      markerEl.style.zIndex = isSelected ? '20' : '1';
    });
  }, [selectedListingId]);

  return (
    <div className="relative w-full h-full min-h-[400px] rounded-3xl overflow-hidden shadow-xs border border-neutral-200 bg-[#e6eff2]">
      <div ref={mapContainer} className="w-full h-full min-h-[500px]" />
    </div>
  );
};
