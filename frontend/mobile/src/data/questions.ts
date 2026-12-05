import type { QuizItem } from '../types';
export const questions: QuizItem[] = [
 {id:'q1',type:'choice',question:'À quoi servent principalement les poumons ?',options:['Digérer les aliments','Faire passer l’oxygène dans le sang','Fabriquer les os'],correct:['Faire passer l’oxygène dans le sang'],explanation:'Dans les poumons, l’oxygène traverse la paroi des alvéoles et rejoint le sang.',organ:'lungs'},
 {id:'q2',type:'recognize',question:'Quel organe est mis en évidence ?',options:['Les poumons','Le diaphragme','La trachée'],correct:['La trachée'],explanation:'La trachée est le tube annelé qui conduit l’air vers les bronches.',organ:'trachea'},
 {id:'q3',type:'locate',question:'Sélectionne le diaphragme sur le schéma.',options:['airway','trachea','bronchi','lungs','diaphragm'],correct:['diaphragm'],explanation:'Le diaphragme est le muscle en forme de dôme situé sous les poumons.',organ:'diaphragm'},
 {id:'q4',type:'match',question:'Associe chaque organe à son rôle.',options:['Trachée','Poumons','Diaphragme'],correct:['Conduire l’air','Échanger les gaz','Faire varier le volume du thorax'],explanation:'La trachée conduit l’air, les poumons échangent les gaz et le diaphragme fait varier le volume du thorax.',organ:'lungs'},
 {id:'q5',type:'order',question:'Remets le trajet de l’air dans le bon ordre.',options:['Poumons','Trachée','Nez ou bouche','Bronches'],correct:['Nez ou bouche','Trachée','Bronches','Poumons'],explanation:'L’air entre par le nez ou la bouche, descend dans la trachée, puis les bronches et arrive aux poumons.',organ:'bronchi'},
];
