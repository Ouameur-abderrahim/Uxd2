import { useEffect, useRef } from 'react';
import { useFrame, type ThreeEvent } from '@react-three/fiber';
import * as THREE from 'three';
import type { OrganId, ViewerState } from '../../types';
interface Props {viewer:ViewerState;onSelect:(id:OrganId)=>void;reduced:boolean}
export function RespiratoryModel({viewer,onSelect,reduced}:Props){const lungs=useRef<THREE.Group>(null),diaphragm=useRef<THREE.Mesh>(null),particle=useRef<THREE.Mesh>(null);const elapsed=useRef(viewer.phase*2);useEffect(()=>{elapsed.current=viewer.phase*2},[viewer.phase]);useFrame((_,delta)=>{if(viewer.animation&&!reduced)elapsed.current+=delta*viewer.speed;const breath=Math.sin(elapsed.current*1.6);if(lungs.current)lungs.current.scale.set(1+(viewer.animation?breath*.045:0),1+(viewer.animation?breath*.025:0),1);if(diaphragm.current)diaphragm.current.position.y=-1.6-(viewer.animation?breath*.12:0);if(particle.current){const t=(elapsed.current%4)/4;particle.current.position.set(t>.55?(t-.55)*1.8:0,2-t*3.2,.5);particle.current.visible=viewer.animation&&!reduced}});
 const respiratory=viewer.layers.find(l=>l.id==='respiratory')!;
 function material(id:OrganId,color:string){const faded=viewer.isolated&&viewer.isolated!==id;return <meshStandardMaterial color={color} roughness={.48} metalness={.02} transparent opacity={faded?.08:respiratory.opacity} emissive={viewer.selected===id?'#8054bf':'#000000'} emissiveIntensity={.25}/>}
 function visible(id:OrganId){return respiratory.visible&&!viewer.hidden.includes(id)}
 function click(id:OrganId){return(e:ThreeEvent<MouseEvent>)=>{e.stopPropagation();onSelect(id)}}
 return <group>
 <mesh position={[0,.15,-.3]} scale={[1.75,2.6,.65]}><sphereGeometry args={[1,32,32]}/><meshStandardMaterial color="#bcd6cf" transparent opacity={.09} depthWrite={false}/></mesh>
 {visible('airway')&&<group onClick={click('airway')}><mesh position={[0,2.12,0]} scale={[.5,.55,.42]}><sphereGeometry args={[1,32,24]}/>{material('airway','#E8BEAA')}</mesh><mesh position={[0,2.1,.43]} rotation={[0,0,Math.PI/2]}><capsuleGeometry args={[.08,.2,8,16]}/>{material('airway','#BA8496')}</mesh></group>}
 {visible('trachea')&&<group onClick={click('trachea')}><mesh position={[0,1.05,.15]}><cylinderGeometry args={[.16,.18,1.5,24]}/>{material('trachea','#87B6AD')}</mesh>{Array.from({length:10},(_,i)=><mesh key={i} position={[0,.43+i*.14,.15]} rotation={[Math.PI/2,0,0]}><torusGeometry args={[.17,.027,8,24]}/>{material('trachea','#C4DED6')}</mesh>)}</group>}
 <group ref={lungs}>{visible('lungs')&&[-1,1].map(side=><group key={side} onClick={click('lungs')}><mesh position={[side*.75,-.35,.05]} rotation={[0,0,side*.16]} scale={[.61,1.25,.52]}><sphereGeometry args={[1,40,32]}/>{material('lungs',side<0?'#E89DB4':'#EBA9BB')}</mesh><mesh position={[side*.9,-1,.05]} scale={[.53,.42,.48]}><sphereGeometry args={[1,32,24]}/>{material('lungs','#E7A0B7')}</mesh></group>)}</group>
 {visible('bronchi')&&<group onClick={click('bronchi')}>{[-1,1].map(side=><group key={side}><mesh position={[side*.32,.15,.48]} rotation={[0,0,side*.7]}><cylinderGeometry args={[.09,.12,.9,16]}/>{material('bronchi','#F8D5D6')}</mesh>{[0,1,2].map((n)=><mesh key={n} position={[side*(.54+n*.12),-.35-n*.28,.48]} rotation={[0,0,side*(n%2?.6:-.45)]}><cylinderGeometry args={[.035,.055,.63,12]}/>{material('bronchi','#F8D5D6')}</mesh>)}</group>)}</group>}
 {visible('diaphragm')&&<mesh ref={diaphragm} onClick={click('diaphragm')} position={[0,-1.6,0]} scale={[1.5,.22,.65]}><sphereGeometry args={[1,40,24]}/>{material('diaphragm','#A08ACA')}</mesh>}
 {viewer.layers.find(l=>l.id==='skeleton')?.visible&&<group>{Array.from({length:6},(_,i)=><mesh key={i} position={[0,.7-i*.36,-.02]} rotation={[Math.PI/2,0,0]} scale={[1.2+i*.04,.7,1]}><torusGeometry args={[1,.035,8,48,Math.PI*1.8]}/><meshStandardMaterial color="#FFF5D9" transparent opacity={viewer.layers[0].opacity}/></mesh>)}</group>}
 {viewer.layers.find(l=>l.id==='muscles')?.visible&&[-1,1].map(s=><mesh key={s} position={[s*.95,.2,.65]} scale={[.72,1.4,.13]}><sphereGeometry args={[1,24,20]}/><meshStandardMaterial color="#CB7188" transparent opacity={viewer.layers[1].opacity}/></mesh>)}
 {viewer.layers.find(l=>l.id==='cardiovascular')?.visible&&<mesh position={[.25,-.3,.7]} rotation={[0,0,-.3]} scale={[.3,.45,.25]}><sphereGeometry args={[1,24,20]}/><meshStandardMaterial color="#D64D70" transparent opacity={viewer.layers[3].opacity}/></mesh>}
 {viewer.layers.find(l=>l.id==='internal')?.visible&&<mesh position={[-.35,-2.02,.1]} scale={[.7,.3,.35]}><sphereGeometry args={[1,24,20]}/><meshStandardMaterial color="#B19BDA" transparent opacity={viewer.layers[4].opacity}/></mesh>}
 <mesh ref={particle}><sphereGeometry args={[.065,16,16]}/><meshBasicMaterial color="#FFF0B8"/></mesh>
 </group>
}
