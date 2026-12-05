import type { AnatomySystem } from '../types';
export const systems: AnatomySystem[] = [
 {id:'respiratory',name:'Système respiratoire',short:'Respirer',description:'Suis le voyage de l’air, du nez jusqu’aux poumons.',count:5,duration:'5–10 min',color:'mint',available:true,icon:'wind'},
 {id:'cardiovascular',name:'Système cardiovasculaire',short:'Faire circuler',description:'Découvre le cœur et les chemins du sang.',count:4,duration:'8 min',color:'rose',available:false,icon:'heart'},
 {id:'skeletal',name:'Système squelettique',short:'Se tenir debout',description:'Rencontre les os qui soutiennent ton corps.',count:8,duration:'10 min',color:'yellow',available:false,icon:'bone'},
 {id:'muscular',name:'Système musculaire',short:'Bouger',description:'Comprends comment tes muscles te font bouger.',count:6,duration:'8 min',color:'peach',available:false,icon:'muscle'},
 {id:'digestive',name:'Système digestif',short:'Faire le plein',description:'Accompagne les aliments dans leur aventure.',count:5,duration:'10 min',color:'lavender',available:false,icon:'apple'},
 {id:'nervous',name:'Système nerveux',short:'Penser et ressentir',description:'Explore le réseau des messages de ton corps.',count:4,duration:'8 min',color:'blue',available:false,icon:'brain'},
];
