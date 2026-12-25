// Drawings made for OnBazr: category icons and the street of shops on the home page.

const paths: Record<string, string> = {
  all: 'M5 5h5v5H5zM14 5h5v5h-5zM5 14h5v5H5zM14 14h5v5h-5z',
  perfume: 'M9 3h6v3H9zM10.5 6v3M13.5 6v3M7 9h10a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2v-8a2 2 0 0 1 2-2zM9 15h6',
  'islamic-gifts': 'M15 3.5a8.5 8.5 0 1 0 5.5 13A7 7 0 0 1 15 3.5zM18 6l.8 1.8 1.8.8-1.8.8L18 11.2l-.8-1.8-1.8-.8 1.8-.8z',
  fashion: 'M12 8V7a2 2 0 1 0-2-2M12 8l9 8a1.2 1.2 0 0 1-.8 2H3.8a1.2 1.2 0 0 1-.8-2z',
  food: 'M4 12h16a8 8 0 0 1-16 0zM3 12h18M8 9c-1-1.5 1-2.5 0-4M12 9c-1-1.5 1-2.5 0-4M16 9c-1-1.5 1-2.5 0-4',
  services: 'M14.5 4a5 5 0 0 0-4.7 6.7L4 16.5V20h3.5l5.8-5.8A5 5 0 0 0 20 9.5l-3 3-3.5-.5-.5-3.5 3-3a5 5 0 0 0-1.500-1.500z',
  mobiles: 'M8 3h8a1.500 1.500 0 0 1 1.500 1.500v15A1.500 1.500 0 0 1 16 21H8a1.500 1.500 0 0 1-1.500-1.500v-15A1.500 1.500 0 0 1 8 3zM11 18h2',
  electronics: 'M5 6h14v9H5zM2.500 19h19M10 15v4M14 15v4',
  beauty: 'M10 3h4v6h-4zM9 9h6v4H9zM8 13h8v8H8z',
  home: 'M4 11l8-7 8 7M6 10v10h12V10M10 20v-5h4v5',
  appliances: 'M3 5h18v11H3zM8 20h8M12 16v4',
  toys: 'M7.500 3.500a2 2 0 1 0 0 4M16.500 3.500a2 2 0 1 1 0 4M12 7a4 4 0 1 0 0 8 4 4 0 0 0 0-8zM9 15l-2 5M15 15l2 5M10.500 10.500h.01M13.500 10.500h.01',
  auto: 'M4 15l1.500-5A2 2 0 0 1 7.400 8.500h9.200a2 2 0 0 1 1.900 1.500L20 15M3 15h18v3H3zM7 18v1.500M17 18v1.500',
  sports: 'M15 3.500a4.500 4.500 0 0 1 5.500 5.500L14 15.500 8.500 10zM9 15l-5 5',
  furniture: 'M5 11V8a2 2 0 0 1 2-2h10a2 2 0 0 1 2 2v3M3 13a2 2 0 0 1 4 0v2h10v-2a2 2 0 0 1 4 0v5H3zM6 18v2M18 18v2',
  music: 'M9 18V6l10-2v12M9 18a3 3 0 1 1-6 0 3 3 0 0 1 6 0zM19 16a3 3 0 1 1-6 0 3 3 0 0 1 6 0z',
  'two-wheelers': 'M6 15a3 3 0 1 0 0 6 3 3 0 0 0 0-6zM18 15a3 3 0 1 0 0 6 3 3 0 0 0 0-6zM9 18h6M15 18l-2.500-8H9M15.500 6l1 2.500h2',
  pin: 'M12 21s7-6.200 7-11.5a7 7 0 1 0-14 0C5 14.8 12 21 12 21zM12 12a2.5 2.5 0 1 0 0-5 2.500 2.500 0 0 0 0 5z',
  user: 'M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8zM4 21a8 8 0 0 1 16 0',
  search: 'M11 4a7 7 0 1 0 0 14 7 7 0 0 0 0-14zM20 20l-4-4',
}

export function Icon({ name, size = 24 }: { name: string; size?: number }) {
  return (
    <svg width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7"
      strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      <path d={paths[name] ?? paths.all} />
    </svg>
  )
}

function Stall({ x, wall, awning, icon }: { x: number; wall: string; awning: string; icon: string }) {
  return (
    <g transform={`translate(${x} 0)`}>
      <rect x="6" y="84" width="112" height="146" rx="10" fill={wall} />
      <rect x="22" y="142" width="38" height="88" rx="6" fill="#3d2a1f" opacity=".75" />
      <rect x="68" y="142" width="36" height="46" rx="6" fill="#fff8e6" />
      <g transform="translate(74 152)" color="#7a4a1d"><path d={paths[icon]} fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" /></g>
      {[0, 1, 2, 3].map(i => (
        <path key={i} d={`M${i * 31} 96h31v26a15.5 13 0 0 1-31 0z`} fill={i % 2 ? '#fff8e6' : awning} />
      ))}
      <rect x="0" y="86" width="124" height="14" rx="7" fill={awning} />
      <rect x="34" y="62" width="56" height="16" rx="8" fill="#fff8e6" />
    </g>
  )
}

export function Street() {
  return (
    <svg className="street" viewBox="0 0 400 250" role="img" aria-label="Drawing of a street of small shops">
      <circle cx="330" cy="46" r="30" fill="#ffd27a" />
      <path d="M10 34C70 62 130 62 196 34s130-20 196 6" fill="none" stroke="#fff" strokeOpacity=".5" strokeWidth="1.5" />
      {[40, 76, 112, 150, 232, 270, 308].map((x, i) => (
        <path key={x} d={`M${x - 6} ${i < 4 ? 46 + (i % 3) * 3 : 30 + (i % 3) * 3}h12l-6 13z`} fill={['#ffd27a', '#ff9a76', '#8fe0c6'][i % 3]} />
      ))}
      <Stall x={4} wall="#f6b48f" awning="#d9534f" icon="perfume" />
      <Stall x={138} wall="#bfe3d0" awning="#1f8a70" icon="islamic-gifts" />
      <Stall x={272} wall="#c9d4f5" awning="#4a63c4" icon="fashion" />
      <rect x="0" y="228" width="400" height="8" rx="4" fill="#fff" opacity=".35" />
    </svg>
  )
}
