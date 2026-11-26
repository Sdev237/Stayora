import React from 'react';
import { SearchBar } from './SearchBar';
import { UserMenu } from './UserMenu';

interface NavbarProps {
  searchQuery: string;
  onSearchChange: (query: string) => void;
  onOpenCreateListing?: () => void;
  onOpenTrips?: () => void;
  onOpenHostReservations?: () => void;
}

export const Navbar: React.FC<NavbarProps> = ({
  searchQuery,
  onSearchChange,
  onOpenCreateListing,
  onOpenTrips,
  onOpenHostReservations,
}) => {
  return (
    <header className="sticky top-0 z-30 bg-white border-b border-neutral-200/80 transition-all duration-200">
      <div className="max-w-[1760px] mx-auto px-4 sm:px-6 md:px-10 lg:px-16 h-20 flex items-center justify-between gap-4">
        {/* Left: Logo */}
        <div className="flex items-center gap-2 cursor-pointer shrink-0 select-none transition hover:opacity-95" onClick={() => onSearchChange('')}>
          <img
            src="/staycozy-logo.png"
            alt="StayCozy"
            className="h-10 w-auto object-contain hidden sm:block"
          />
          <img
            src="/staycozy-icon.png"
            alt="StayCozy"
            className="h-9 w-auto object-contain sm:hidden"
          />
        </div>

        {/* Center: Search Bar Capsule */}
        <div className="flex-1 max-w-md mx-2">
          <SearchBar searchQuery={searchQuery} onSearchChange={onSearchChange} />
        </div>

        {/* Right: Host Switch & Profile */}
        <div className="shrink-0">
          <UserMenu
            onOpenCreateListing={onOpenCreateListing}
            onOpenTrips={onOpenTrips}
            onOpenHostReservations={onOpenHostReservations}
          />
        </div>
      </div>
    </header>
  );
};

