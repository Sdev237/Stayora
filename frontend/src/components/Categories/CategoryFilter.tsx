import React, { useRef } from 'react';
import { ChevronLeft, ChevronRight } from 'lucide-react';

export interface CategoryItem {
  id: string;
  name: string;
  iconSrc: string;
}

export const CATEGORIES: CategoryItem[] = [
  { id: 'all', name: 'Tout', iconSrc: '/icons/cat-all.png' },
  { id: 'Amazing pools', name: 'Piscines remarquables', iconSrc: '/icons/cat-pools.png' },
  { id: 'Cabins', name: 'Cabanes & Chalets', iconSrc: '/icons/cat-cabins.png' },
  { id: 'Beachfront', name: 'Bord de mer', iconSrc: '/icons/cat-beachfront.png' },
  { id: 'Mansions', name: "Demeures d'exception", iconSrc: '/icons/cat-mansions.png' },
  { id: 'Iconic cities', name: 'Villes emblématiques', iconSrc: '/icons/cat-cities.png' },
  { id: 'Tropical', name: 'Tropical & Forêt', iconSrc: '/icons/cat-tropical.png' },
  { id: 'Lakefront', name: 'Au bord du lac', iconSrc: '/icons/cat-lakefront.png' },
  { id: 'Camping', name: 'Campings insolites', iconSrc: '/icons/cat-camping.png' },
];

interface CategoryFilterProps {
  selectedCategory: string;
  onSelectCategory: (category: string) => void;
}

export const CategoryFilter: React.FC<CategoryFilterProps> = ({
  selectedCategory,
  onSelectCategory,
}) => {
  const scrollRef = useRef<HTMLDivElement>(null);

  const scroll = (direction: 'left' | 'right') => {
    if (scrollRef.current) {
      const offset = direction === 'left' ? -300 : 300;
      scrollRef.current.scrollBy({ left: offset, behavior: 'smooth' });
    }
  };

  return (
    <div className="relative border-b border-neutral-200/60 bg-white py-3.5">
      <div className="max-w-[1760px] mx-auto px-4 sm:px-6 md:px-10 lg:px-16 flex items-center gap-3">
        {/* Scroll Left Button */}
        <button
          onClick={() => scroll('left')}
          className="hidden md:flex w-8 h-8 rounded-full border border-neutral-300 bg-white items-center justify-center hover:shadow-md hover:scale-105 transition shrink-0 z-10 cursor-pointer"
          aria-label="Défiler vers la gauche"
        >
          <ChevronLeft className="w-4 h-4 text-airbnb-dark" />
        </button>

        {/* Categories container */}
        <div
          ref={scrollRef}
          className="flex items-center overflow-x-auto no-scrollbar scroll-smooth flex-1 py-1"
        >
          <div className="flex items-center gap-7 sm:gap-9 mx-auto w-max">
            {CATEGORIES.map((cat) => {
              const isSelected = selectedCategory === cat.id;

              return (
                <button
                  key={cat.id}
                  onClick={() => onSelectCategory(cat.id)}
                  className={`flex flex-col items-center gap-1.5 pb-2 transition cursor-pointer shrink-0 border-b-2 group ${
                    isSelected
                      ? 'border-airbnb-dark text-airbnb-dark font-semibold'
                      : 'border-transparent text-airbnb-gray hover:text-airbnb-dark hover:border-neutral-300'
                  }`}
                >
                  <img
                    src={cat.iconSrc}
                    alt={cat.name}
                    className={`w-9 h-9 object-contain select-none transition-transform duration-200 group-hover:scale-110 ${
                      isSelected ? 'scale-105 opacity-100' : 'opacity-90 group-hover:opacity-100'
                    }`}
                    draggable={false}
                  />
                  <span className="text-xs tracking-tight whitespace-nowrap">
                    {cat.name}
                  </span>
                </button>
              );
            })}
          </div>
        </div>

        {/* Scroll Right Button */}
        <button
          onClick={() => scroll('right')}
          className="hidden md:flex w-8 h-8 rounded-full border border-neutral-300 bg-white items-center justify-center hover:shadow-md hover:scale-105 transition shrink-0 z-10 cursor-pointer"
          aria-label="Défiler vers la droite"
        >
          <ChevronRight className="w-4 h-4 text-airbnb-dark" />
        </button>
      </div>
    </div>
  );
};
