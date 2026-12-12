import {useEffect,useRef,type ReactNode} from 'react';
import {X} from 'lucide-react';

import {
 ArrowCounterClockwiseIcon, CalendarIcon, CompassIcon, CpuIcon, CrownIcon, DiamondIcon, FireIcon,
 FootprintsIcon, HeartIcon, HourglassIcon, InfinityIcon, LightningIcon, LinkIcon, MedalIcon,
 LockSimpleIcon, MoonStarsIcon, RankingIcon, SunHorizonIcon, TrophyIcon
} from '@phosphor-icons/react';

const achievementIcons = {
 first: ['steps', FootprintsIcon], fire: ['flame', FireIcon], loyal: ['link', LinkIcon],
 dedicated: ['bolt', LightningIcon], time: ['clock', HourglassIcon], diamond: ['diamond', DiamondIcon],
 master: ['master', TrophyIcon], endless: ['infinity', InfinityIcon], veteran: ['crown', CrownIcon],
 legend: ['star', MedalIcon], night: ['moon', MoonStarsIcon], early: ['sun', SunHorizonIcon],
 explorer: ['orbit', CompassIcon], top: ['top', RankingIcon], anniversary: ['calendar', CalendarIcon],
 comeback: ['return', ArrowCounterClockwiseIcon], power: ['power', CpuIcon], favorite: ['heart', HeartIcon]
} as const;
const iconForSymbol = Object.fromEntries(Object.values(achievementIcons));

export function AchievementIcon({id,symbol,size=17}:{id?:string;symbol?:string;size?:number}){
 const Icon = (id ? achievementIcons[id as keyof typeof achievementIcons]?.[1] : undefined)
  ?? iconForSymbol[symbol ?? ''] ?? MedalIcon;
 return <Icon size={size} weight="regular" aria-hidden="true"/>;
}

export function AchievementEmblem({id,level,rarity=0}:{id:string;level:number;rarity?:number}){
 const tier=Math.min(3,Math.max(rarity,level-1));
 return <span className={'achievement-emblem '+(level?'earned':'sealed')} aria-hidden="true">
 <svg viewBox="0 0 80 80" fill="none" stroke="currentColor">
  <path className="outer" d="M40 3 72 21.5v37L40 77 8 58.5v-37z"/>
  <path className="inner" d="M40 9 67 24.5v31L40 71 13 55.5v-31z"/>
  <circle className="ring" cx="40" cy="40" r="23"/>
  {tier>=1&&<path className="accent" d="m40 9 4 4-4 4-4-4z M40 63l4 4-4 4-4-4z M13 30h5m44 0h5M13 50h5m44 0h5"/>}
  {tier>=2&&<path className="corner" d="m8 29 0-8 7-4m50 0 7 4v8m0 22v8l-7 4m-50 0-7-4v-8 M35 6l5-3 5 3m-10 68 5 3 5-3"/>}
  {tier>=3&&<><circle className="ring" cx="40" cy="40" r="26" strokeDasharray="2 3"/><path className="accent" d="M3 32v16m74-16v16M20 13l8-5m24 0 8 5M20 67l8 5m24 0 8-5"/></>}
 </svg><span className="emblem-center"><AchievementIcon id={id} size={38}/></span>{!level&&<span className="emblem-lock"><LockSimpleIcon weight="bold"/></span>}</span>;
}
export function AchievementDetails({title,close,children}:{title:string;close:()=>void;children:ReactNode}){
 const dialog=useRef<HTMLDialogElement>(null);
 useEffect(()=>{const node=dialog.current;if(node&&!node.open)node.showModal();return()=>node?.close();},[]);
 return <dialog ref={dialog} className="achievement-dialog" aria-label={title} onCancel={e=>{e.preventDefault();close();}} onClick={e=>{if(e.target===e.currentTarget)close();}}>
 <div className="achievement-sheet"><button className="icon-btn sheet-close" aria-label={title} onClick={close}><X size={16}/></button>{children}</div>
 </dialog>;
}
