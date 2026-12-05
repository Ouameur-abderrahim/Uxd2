import type { Progress, ViewerState } from '../types';
export const emptyProgress = (): Progress => ({discoveries:{},mission:false,animations:0,seconds:0,results:[],badges:[],activity:[],onboarding:false});
export const defaultViewer = (): ViewerState => ({selected:null,isolated:null,hidden:[],animation:false,speed:1,phase:0,tool:'rotate',camera:[0,0.5,8],target:[0,0,0],layers:[
 {id:'skeleton',name:'Squelette',visible:false,opacity:.25,color:'#E8DCCA'},
 {id:'muscles',name:'Muscles',visible:false,opacity:.18,color:'#CB7188'},
 {id:'respiratory',name:'Système respiratoire',visible:true,opacity:1,color:'#E994AB'},
 {id:'cardiovascular',name:'Système cardiovasculaire',visible:false,opacity:.8,color:'#D64D70'},
 {id:'internal',name:'Organes internes',visible:false,opacity:.45,color:'#B19BDA'},
]});
