import { useEffect, useRef } from 'react';
import { useThree } from '@react-three/fiber';
import { OrbitControls } from '@react-three/drei';
import { MOUSE } from 'three';
import type { OrbitControls as OrbitControlsImpl } from 'three-stdlib';
import { useAppStore } from '../../store/useAppStore';
import type { ViewerState } from '../../types';
export function Controls({viewer}:{viewer:ViewerState}){const camera=useThree(s=>s.camera);const controls=useRef<OrbitControlsImpl>(null);const set=useAppStore(s=>s.setViewer);useEffect(()=>{camera.position.set(...viewer.camera);controls.current?.target.set(...viewer.target);controls.current?.update()},[viewer.camera,viewer.target,camera]);return <OrbitControls ref={controls} enableDamping minDistance={3} maxDistance={13} enablePan mouseButtons={{LEFT:viewer.tool==='pan'?MOUSE.PAN:MOUSE.ROTATE,MIDDLE:MOUSE.DOLLY,RIGHT:MOUSE.PAN}} onEnd={()=>{if(controls.current)set({camera:camera.position.toArray() as [number,number,number],target:controls.current.target.toArray() as [number,number,number]})}}/>}
