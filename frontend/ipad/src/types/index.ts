export type Mode = '3d' | 'ar' | 'vr';
export type OrganId = 'airway' | 'trachea' | 'bronchi' | 'lungs' | 'diaphragm';
export interface Profile { id: string; name: string; age: number; grade: string; avatar: string; role: 'child' | 'adult' }
export interface Organ { id: OrganId; name: string; scientific: string; role: string; location: string; description: string; fact: string; relation: string; color: string; }
export interface AnatomySystem { id: string; name: string; short: string; description: string; count: number; duration: string; color: string; available: boolean; icon: string }
export interface QuizItem { id: string; type: 'choice'|'recognize'|'locate'|'match'|'order'; question: string; options: string[]; correct: string[]; explanation: string; organ: OrganId }
export interface QuizResult { score: number; answers: string[][]; date: string; before: number; after: number; previousBest: number; }
export interface Progress { discoveries: Partial<Record<OrganId,string>>; mission: boolean; animations: number; seconds: number; results: QuizResult[]; badges: string[]; activity: { label: string; date: string }[]; onboarding: boolean; }
export interface Layer { id: string; name: string; visible: boolean; opacity: number; color: string }
export interface ViewerState { selected: OrganId|null; isolated: OrganId|null; hidden: OrganId[]; layers: Layer[]; animation: boolean; speed: number; phase: number; tool: 'rotate'|'pan'; camera: [number,number,number]; target: [number,number,number]; }
