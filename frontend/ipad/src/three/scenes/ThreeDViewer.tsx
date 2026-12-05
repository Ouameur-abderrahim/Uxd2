import { Component, Suspense, useEffect, useRef, useState, type ReactNode } from 'react';
import { Canvas } from '@react-three/fiber';
import { ContactShadows } from '@react-three/drei';
import { Controls } from '../controls/Controls';
import { useReducedMotion } from 'framer-motion';
import { useAppStore } from '../../store/useAppStore';
import type { OrganId, ViewerState } from '../../types';
import { RespiratoryModel } from '../models/RespiratoryModel';
import { AnatomyArt } from '../../components/anatomy/AnatomyArt';
import { webglAvailable } from '../../pages/onboarding/OnboardingPages';
class SceneBoundary extends Component<{children:ReactNode;fallback:ReactNode},{failed:boolean}>{state={failed:false};static getDerivedStateFromError(){return {failed:true}}render(){return this.state.failed?this.props.fallback:this.props.children}}
export function ThreeDViewer({onSelect,ghost=false}:{onSelect:(id:OrganId)=>void;ghost?:boolean}){const viewer=useAppStore(s=>s.viewer),reduced=useAppStore(s=>s.settings.reducedMotion),osReduced=useReducedMotion();const [webgl]=useState(webglAvailable);const fallback=<div className="viewer-fallback"><AnatomyArt selected={viewer.selected} onSelect={onSelect}/><p>Schéma interactif · la 3D n’est pas disponible sur cet appareil.</p></div>;function keyboard(e:React.KeyboardEvent<HTMLDivElement>){
 if(e.target!==e.currentTarget)return;
 const set=useAppStore.getState().setViewer;
 const offset=viewer.camera.map((v,i)=>v-viewer.target[i]);
 if(e.key==='ArrowLeft'||e.key==='ArrowRight'){
 e.preventDefault();const angle=e.key==='ArrowLeft'?-.15:.15;
 set({camera:[viewer.target[0]+offset[0]*Math.cos(angle)+offset[2]*Math.sin(angle),viewer.camera[1],viewer.target[2]+offset[2]*Math.cos(angle)-offset[0]*Math.sin(angle)]});
 }else if(e.key==='ArrowUp'||e.key==='ArrowDown'){e.preventDefault();set({camera:[viewer.camera[0],Math.max(-5,Math.min(5,viewer.camera[1]+(e.key==='ArrowUp'?.3:-.3))),viewer.camera[2]]})}
 else if(e.key==='+'||e.key==='-'){e.preventDefault();const f=e.key==='+'?.85:1.15;const distance=Math.hypot(...offset)*f;if(distance>=3&&distance<=13)set({camera:offset.map((v,i)=>viewer.target[i]+v*f) as [number,number,number]})}
 else if(e.key==='Home'){e.preventDefault();set({camera:[0,.5,8],target:[0,0,0]})}
 }
 return <div className={`three-viewer ${ghost?'ghost':''}`} role="group" tabIndex={0} onKeyDown={keyboard} aria-label="Modèle anatomique 3D. Flèches pour tourner, plus et moins pour zoomer, Début pour recentrer. Sélectionne les organes avec les boutons sous le modèle.">{webgl?<SceneBoundary fallback={fallback}><Suspense fallback={<div className="state">Chargement du modèle…</div>}><Canvas camera={{position:viewer.camera,fov:42}} dpr={[1,1.6]} gl={{antialias:true,alpha:true}} fallback={fallback}><ambientLight intensity={1.7}/><directionalLight position={[4,5,6]} intensity={3}/><directionalLight position={[-4,1,2]} intensity={1.2} color="#E9DBFF"/><RespiratoryModel viewer={viewer} onSelect={onSelect} reduced={reduced||!!osReduced}/><ContactShadows position={[0,-2.5,0]} opacity={.18} scale={8} blur={3} far={4}/><Controls viewer={viewer}/></Canvas></Suspense></SceneBoundary>:fallback}</div>}
