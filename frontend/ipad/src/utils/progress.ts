import type { Progress } from '../types';
import { questions } from '../data/questions';
export const completion = (p:Progress) => Math.round(Object.keys(p.discoveries).length/5*60+(p.mission?20:0)+(p.results.length?20:0));
export const bestScore = (p:Progress) => Math.max(0,...p.results.map(r=>r.score));
export const correctAnswer = (index:number,answer:string[]) => JSON.stringify(questions[index].correct)===JSON.stringify(answer);
export const gradeQuiz = (answers:string[][]) => questions.reduce((n,_,i)=>n+(correctAnswer(i,answers[i]??[])?1:0),0);
export function earnedBadges(p:Progress) {const ids:string[]=[];const count=Object.keys(p.discoveries).length;if(count)ids.push('first');if(count===5)ids.push('respiratory');if(p.mission)ids.push('mission');if(bestScore(p)===5)ids.push('perfect');if(new Set(p.activity.map(a=>new Date(a.date).toLocaleDateString('en-CA'))).size>=7)ids.push('week');if(count===5&&p.mission&&bestScore(p)===5)ids.push('expert');return ids;}
export function streak(p:Progress) {const days=new Set(p.activity.map(a=>new Date(a.date).toLocaleDateString('en-CA')));let n=0;const d=new Date();if(!days.has(d.toLocaleDateString('en-CA')))d.setDate(d.getDate()-1);while(days.has(d.toLocaleDateString('en-CA'))){n++;d.setDate(d.getDate()-1);}return n;}
