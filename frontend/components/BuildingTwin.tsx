"use client";
import { Canvas } from "@react-three/fiber";
import { OrbitControls } from "@react-three/drei";

function Block({ position, height, color }: { position: [number, number, number]; height: number; color: string }) {
  return <mesh position={[position[0], height / 2, position[2]]} castShadow><boxGeometry args={[1.1, height, 1.1]}/><meshStandardMaterial color={color} roughness={0.62}/></mesh>;
}
export default function BuildingTwin() {
  return <div className="h-64 overflow-hidden rounded-2xl bg-gradient-to-b from-[#eef9f3] to-[#d7eee1]"><Canvas camera={{ position: [5, 4.5, 6], fov: 42 }} shadows><ambientLight intensity={1.5}/><directionalLight position={[4, 7, 3]} intensity={2} castShadow/><Block position={[-1.25, 0, 0]} height={2.5} color="#347a62"/><Block position={[0, 0, 0]} height={3.7} color="#155f4b"/><Block position={[1.25, 0, 0]} height={2.1} color="#6bab83"/><mesh rotation={[-Math.PI/2, 0, 0]} position={[0, -0.04, 0]}><planeGeometry args={[7, 5]}/><meshStandardMaterial color="#d6eadd"/></mesh><OrbitControls enablePan={false} minDistance={4} maxDistance={10}/></Canvas></div>;
}
