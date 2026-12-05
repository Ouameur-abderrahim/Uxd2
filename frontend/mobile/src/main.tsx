import { Component, StrictMode, useEffect, type ReactNode } from 'react';
import { createRoot } from 'react-dom/client';
import { BrowserRouter } from 'react-router-dom';
import { MotionConfig } from 'framer-motion';
import { AppRoutes } from './routes/AppRoutes';
import { useAppStore } from './store/useAppStore';
import { ErrorState, ToastNotification } from './components/common/UI';
import '@fontsource/nunito/latin-600.css';
import '@fontsource/nunito/latin-700.css';
import '@fontsource/nunito/latin-800.css';
import '@fontsource/nunito/latin-900.css';
import '@fontsource/inter/latin-400.css';
import '@fontsource/inter/latin-500.css';
import '@fontsource/inter/latin-600.css';
import './styles/index.css';
class ErrorBoundary extends Component<{children:ReactNode},{error:boolean}>{state={error:false};static getDerivedStateFromError(){return {error:true}}render(){return this.state.error?<ErrorState onRetry={()=>{this.setState({error:false});window.location.assign('/home')}}/>:this.props.children}}
function App(){const settings=useAppStore(s=>s.settings),notify=useAppStore(s=>s.notify);useEffect(()=>{document.documentElement.dataset.largeText=String(settings.largeText);document.documentElement.dataset.contrast=String(settings.contrast);document.documentElement.dataset.reducedMotion=String(settings.reducedMotion);document.documentElement.lang='fr'},[settings]);useEffect(()=>{const callback=()=>notify('Le stockage est indisponible. Ta progression restera disponible pendant cette session seulement.');window.addEventListener('anatomia-storage-error',callback);return()=>window.removeEventListener('anatomia-storage-error',callback)},[notify]);return <MotionConfig reducedMotion={settings.reducedMotion?'always':'user'}><AppRoutes/><ToastNotification/></MotionConfig>}
createRoot(document.getElementById('root')!).render(<StrictMode><BrowserRouter><ErrorBoundary><App/></ErrorBoundary></BrowserRouter></StrictMode>);
