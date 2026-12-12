import {useEffect,useRef,useState} from 'react';

const endpoint = 'https://coding-presence-achievements.toterkabluki.workers.dev/v1/achievements';
const storageKey = 'coding-presence.community';
type Totals = {participants:number;earned:Record<string,number>};

function readInstallationId():string|undefined {
 const raw=localStorage.getItem(storageKey);
 if(!raw)return;
 try{
  const saved=JSON.parse(raw);
  if(typeof saved?.id==='string'&&saved.id)return saved.id;
 }catch{}
}

export function useCommunity(enabledWindow:boolean, unlocked:string|undefined, showStats:boolean){
 const [totals,setTotals]=useState<Totals>();
 const [loading,setLoading]=useState(false);
 const [synced,setSynced]=useState(0);
 const queue=useRef(Promise.resolve());
 const sent=useRef('');

 useEffect(()=>{
  if(!enabledWindow||unlocked===undefined)return;
  const savedId=readInstallationId();
  const id=savedId??crypto.randomUUID();
  if(!savedId)localStorage.setItem(storageKey,JSON.stringify({id,enabled:true}));
  const body=JSON.stringify({id,awards:unlocked.split(' ').filter(Boolean)});
  const tag=JSON.stringify([id,unlocked]);
  let active=true;
  function sync(){
   if(document.hidden)return;
   queue.current=queue.current.then(async()=>{
    if(!active||sent.current===tag)return;
    try{
     const response=await fetch(endpoint,{
      method:'PUT',credentials:'omit',
      headers:{'Content-Type':'application/json'},
      body,
      signal:AbortSignal.timeout(7000)
     });
     if(!response.ok)return;
     sent.current=tag;
     if(active)setSynced(n=>n+1);
    }catch{}
   });
  }
  sync();
  const timer=setInterval(sync,60000);
  document.addEventListener('visibilitychange',sync);
  return()=>{active=false;clearInterval(timer);document.removeEventListener('visibilitychange',sync);};
 },[enabledWindow,unlocked]);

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

 return {totals,loading};
}

export function communityPercent(earned:number,participants:number,lang:string){
 const ratio=earned/participants;
 const format=new Intl.NumberFormat(lang,{style:'percent',maximumFractionDigits:1});
 if(ratio>0&&ratio<0.001)return '<'+format.format(0.001);
 if(ratio<1&&ratio>0.999)return '>'+format.format(0.999);
 return format.format(ratio);
}
