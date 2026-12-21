"use client";

import { Canvas } from "@react-three/fiber";
import { OrbitControls } from "@react-three/drei";

export type Space = { id: string; label: string; level: number; color: string };

export default function TwinScene({ spaces, selected, onSelect }: { spaces: Space[]; selected: string; onSelect: (id: string) => void }) {
  const levels = [...new Set(spaces.map(space => space.level))].sort((a, b) => a - b);
  const count = Math.max(1, ...levels.map(level => spaces.filter(space => space.level === level).length));
  const width = Math.max(5, Math.ceil(Math.sqrt(count)) * 2.5);
  return <div className="ww-scene"><Canvas key={width} camera={{ position: [width, width * 0.78, width], fov: 44 }} dpr={[1, 1.5]}
    fallback={<div className="ww-empty">WebGL is unavailable. Switch to the 2D view.</div>}>
    <color attach="background" args={["#f2f7f4"]}/><ambientLight intensity={1.3}/><directionalLight position={[5, 8, 4]} intensity={2}/>
    {levels.map((level, levelIndex) => <group key={level} position={[0, levelIndex * 1.15, 0]}>
      {spaces.filter(space => space.level === level).map((space, index) => {
        const columns = Math.ceil(Math.sqrt(count));
        return <mesh key={space.id} position={[(index % columns - (columns - 1) / 2) * 1.58, 0.47, (Math.floor(index / columns) - (columns - 1) / 2) * 1.35]}
          onClick={event => { event.stopPropagation(); onSelect(space.id); }}>
          <boxGeometry args={[1.45, 0.9, 1.22]}/><meshStandardMaterial color={space.color} emissive={selected === space.id ? "#367b60" : "#000000"} emissiveIntensity={0.46}/>
        </mesh>;
      })}
      <mesh position={[0, -0.06, 0]}><boxGeometry args={[width * 0.73, 0.09, width * 0.68]}/><meshStandardMaterial color="#c8d6cf"/></mesh>
    </group>)}
    <OrbitControls enableRotate enableZoom enablePan minDistance={3} maxDistance={40}/>
  </Canvas></div>;
}
