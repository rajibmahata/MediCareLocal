import React from 'react';

interface AvatarProps {
  name: string;
  /** Size, corner and text size classes, such as "w-12 h-12 rounded-2xl text-sm". */
  className?: string;
}

/** First letters of the name, without a title such as "Dr.". */
export function initialsOf(name: string): string {
  const words = name.replace(/^(dr|डॉ|ডা)\.?\s+/i, '').split(/\s+/).filter(Boolean);
  const letters = words.length > 1 ? [words[0], words[words.length - 1]] : words;
  return letters.map((word) => Array.from(word)[0].toUpperCase()).join('');
}

/** Stands in for a photo until a person uploads one. The name is always written beside it. */
export const Avatar: React.FC<AvatarProps> = ({ name, className = 'w-12 h-12 rounded-2xl text-sm' }) => (
  <span
    aria-hidden="true"
    className={`${className} inline-flex shrink-0 items-center justify-center border border-surface-container-highest bg-surface-container-low font-extrabold text-primary`}
  >
    {initialsOf(name)}
  </span>
);
