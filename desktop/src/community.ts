import {useEffect,useRef,useState} from 'react';

const endpoint = 'https://coding-presence-achievements.toterkabluki.workers.dev/v1/achievements';
const storageKey = 'coding-presence.community';
type Consent = {id:string;enabled:boolean};
type Totals = {participants:number;earned:Record<string,number>};

function readConsent():Consent|null {
 const raw=localStorage.getItem(storageKey);
 if(!raw)return null;
 try{return JSON.parse(raw) as Consent;}catch{return null;}
}

export function useCommunity(enabledWindow:boolean, unlocked:string|undefined, showStats:boolean){
 const [consent,setConsent]=useState(readConsent);
 const [totals,setTotals]=useState<Totals>();
 const [loading,setLoading]=useState(false);
 const [synced,setSynced]=useState(0);
 const queue=useRef(Promise.resolve());
 const sent=useRef('');

 function toggle(){
  const next={id:consent?.id??crypto.randomUUID(),enabled:!consent?.enabled};
  localStorage.setItem(storageKey,JSON.stringify(next));
  setConsent(next);
 }

 useEffect(()=>{
  if(!enabledWindow||!consent||(consent.enabled&&unlocked===undefined))return;
  const {id,enabled}=consent;
  const tag=JSON.stringify([id,unlocked]);
  let active=true;
  function sync(){
   if(document.hidden)return;
   queue.current=queue.current.then(async()=>{
    if(!active||(enabled&&sent.current===tag))return;
    try{
     const response=await fetch(endpoint,{
      method:enabled?'PUT':'DELETE',credentials:'omit',
      headers:{'Content-Type':'application/json'},
      body:enabled?JSON.stringify({id,awards:unlocked!.split(' ').filter(Boolean)}):JSON.stringify({id}),
      signal:AbortSignal.timeout(7000)
     });
     if(!response.ok)return;
     sent.current=enabled?tag:'';
     if(!active)return;
     if(!enabled){
      localStorage.removeItem(storageKey);
      setConsent(null);
     }
     setSynced(n=>n+1);
    }catch{}
   });
  }
  sync();
  const timer=setInterval(sync,60000);
  document.addEventListener('visibilitychange',sync);
  return()=>{active=false;clearInterval(timer);document.removeEventListener('visibilitychange',sync);};
 },[enabledWindow,consent,unlocked]);

 useEffect(()=>{
  if(!showStats)return;
  let active=true;
  const controller=new AbortController();
  setLoading(true);
  fetch(endpoint,{credentials:'omit',signal:AbortSignal.any([controller.signal,AbortSignal.timeout(7000)])})
   .then(async response=>{
    if(!response.ok)throw new Error('Community statistics unavailable');
    const data:Totals=await response.json();
    if(active)setTotals(data);
   })
   .catch(()=>{if(active)setTotals(undefined);})
   .finally(()=>{if(active)setLoading(false);});
  return()=>{active=false;controller.abort();};
 },[showStats,synced]);

 return {participating:!!consent?.enabled,withdrawalPending:!!consent&&!consent.enabled,toggle,totals,loading};
}

export function communityPercent(earned:number,participants:number,lang:string){
 const ratio=earned/participants;
 const format=new Intl.NumberFormat(lang,{style:'percent',maximumFractionDigits:1});
 if(ratio>0&&ratio<0.001)return '<'+format.format(0.001);
 if(ratio<1&&ratio>0.999)return '>'+format.format(0.999);
 return format.format(ratio);
}
