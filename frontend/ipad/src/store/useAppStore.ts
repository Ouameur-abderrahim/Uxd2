import { create } from 'zustand';
import { persist, createJSONStorage } from 'zustand/middleware';
import type { Profile, Progress, ViewerState, OrganId, Mode } from '../types';
import { initialProfiles } from '../data/profiles';
import { emptyProgress, defaultViewer } from '../data/progression';
import { bestScore, completion, earnedBadges, gradeQuiz } from '../utils/progress';
export interface Settings {language:'fr'|'en';volume:number;narration:boolean;subtitles:boolean;largeText:boolean;contrast:boolean;reducedMotion:boolean;sound:boolean;vibration:boolean;camera:'authorized'|'denied'|'unavailable'}
interface AppState {
 user: string|null; remember:boolean; profiles:Profile[]; profileId:string; progress:Record<string,Progress>; system:string; mode:Mode; viewer:ViewerState;
 settings:Settings; toast:string|null; quiz:{started:boolean;index:number;answers:string[][];validated:boolean}|null; missionStep:number; placement:boolean;
 login:(name:string,remember?:boolean)=>void; logout:()=>void; selectProfile:(id:string)=>void; saveProfile:(profile:Profile)=>void;
 updateProgress:(update:(p:Progress)=>Progress)=>void; discover:(id:OrganId)=>void; completeMission:()=>void; finishQuiz:()=>void;
 setViewer:(patch:Partial<ViewerState>)=>void; setSettings:(patch:Partial<Settings>)=>void; notify:(text:string|null)=>void;
 set:(patch:Partial<AppState>)=>void; resetProgress:()=>void;
}
const safeStorage = {getItem:(name:string)=>{try{return localStorage.getItem(name)}catch{return null}},setItem:(name:string,value:string)=>{try{localStorage.setItem(name,value)}catch{window.dispatchEvent(new Event('anatomia-storage-error'))}},removeItem:(name:string)=>{try{localStorage.removeItem(name)}catch{/* storage unavailable */}}};
export const useAppStore=create<AppState>()(persist((set,get)=>({
 user:null,remember:false,profiles:initialProfiles,profileId:'lina',progress:{},system:'respiratory',mode:'3d',viewer:defaultViewer(),quiz:null,missionStep:0,placement:false,
 settings:{language:'fr',volume:65,narration:true,subtitles:true,largeText:false,contrast:false,reducedMotion:false,sound:true,vibration:true,camera:'denied'},toast:null,
 login:(name,remember=false)=>set({user:name,remember}),logout:()=>set({user:null,remember:false,quiz:null}),
 selectProfile:(id)=>set({profileId:id,viewer:defaultViewer(),quiz:null,missionStep:0,placement:false}),
 saveProfile:(profile)=>set(s=>({profiles:s.profiles.some(p=>p.id===profile.id)?s.profiles.map(p=>p.id===profile.id?profile:p):[...s.profiles,profile]})),
 updateProgress:(update)=>{const s=get();const p=update(s.progress[s.profileId]??emptyProgress());p.badges=earnedBadges(p);set({progress:{...s.progress,[s.profileId]:p}})},
 discover:(id)=>{const p=get().progress[get().profileId]??emptyProgress();if(p.discoveries[id])return;get().updateProgress(p=>({...p,discoveries:{...p.discoveries,[id]:new Date().toISOString()},activity:[{label:'Un nouvel organe découvert',date:new Date().toISOString()},...p.activity].slice(0,200)}));get().notify('Nouvelle découverte ajoutée à ton carnet !')},
 completeMission:()=>{get().updateProgress(p=>({...p,mission:true,activity:[{label:'Mission du trajet de l’air terminée',date:new Date().toISOString()},...p.activity].slice(0,200)}));get().notify('Bravo ! Le badge Maître du trajet de l’air est à toi.')},
 finishQuiz:()=>{const answers=get().quiz?.answers??[];get().updateProgress(p=>{const result={score:gradeQuiz(answers),answers,date:new Date().toISOString(),before:completion(p),after:0,previousBest:bestScore(p)};const next={...p,results:[...p.results,result],activity:[{label:`Quiz terminé : ${result.score}/5`,date:result.date},...p.activity].slice(0,200)};result.after=completion(next);return next});set({quiz:null})},
 setViewer:(patch)=>set(s=>({viewer:{...s.viewer,...patch}})),setSettings:(patch)=>set(s=>({settings:{...s.settings,...patch}})),notify:(toast)=>set({toast}),set:(patch)=>set(patch),
 resetProgress:()=>{set(s=>({progress:{...s.progress,[s.profileId]:emptyProgress()},quiz:null,missionStep:0,viewer:defaultViewer()}));get().notify('La progression de ce profil a été réinitialisée.')},
}),{name:'anatomia-ar-v1',storage:createJSONStorage(()=>safeStorage),partialize:({toast,user,remember,...state})=>({...state,remember,user:remember?user:null}),version:1}));
const fallback=emptyProgress();
export const useProgress=()=>useAppStore(s=>s.progress[s.profileId]??fallback);
export const useProfile=()=>useAppStore(s=>s.profiles.find(p=>p.id===s.profileId)??s.profiles[0]);
