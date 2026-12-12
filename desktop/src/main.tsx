import React, {useEffect,useState} from 'react';
import {createRoot} from 'react-dom/client';
import {invoke} from '@tauri-apps/api/core';
import {listen} from '@tauri-apps/api/event';
import {getCurrentWindow} from '@tauri-apps/api/window';
import {Activity, ArrowDown, ArrowUp, BarChart3, Calendar, ChevronDown, Clock, Diamond, Eye, Flame, Heart, Infinity as Infinite, LayoutGrid, Link, Lock, Maximize, Minus, Moon, Orbit, Pin, Plus, Power, RefreshCw, Settings, Star, Sun, Tag, Trash2, Trophy, X, Zap, Crown} from 'lucide-react';
import mark from '../src-tauri/icons/icon.png';
import { AchievementEmblem, AchievementDetails, AchievementIcon } from './AchievementEmblem';
import { communityPercent, useCommunity } from './community';
import './style.css';

type Badge = {Hint?:string;Name:string; Short:string; Description:string; Icon:string; Visible:boolean; Pinned:boolean; Order:number};
type Award = {key:string;id:string;model:string|null; name:string; category:string;condition:string;icon:string;progress:number;target:number;level:number;earned:string|null;visible:boolean;pinned:boolean;order:number;dynamic:boolean};
type Usage = {seconds:number;current:number;record:number;days:number;first:string|null;last:string|null;graph:{date:string;seconds:number}[]};
type Snapshot = { enabled:boolean;connected:boolean;language:string;startup:boolean;Models:Record<string,string>;Personal:Record<string,Badge[]>;Hidden:string[];AutoShow:boolean;Descriptions:boolean;Notifications:boolean;icons:string[];presets:string[];activity:{name:string;details?:string;state?:string;timestamps:{start:number}}|null;badges:Badge[];awards:Award[];total:Usage;codex:Usage;openCode:Usage;perModel:Record<string,Usage>;top:string|null };
const pages = ['overview','models','badges','stats','preview','appearance','settings'] as const;
type Page = typeof pages[number];
const terms: Record<string,[string,string]> = {
 overview:['Overview','Обзор'], models:['Model personalization','Метки моделей'], badges:['Badge collection','Достижения'],
 stats:['Usage statistics','Статистика'], preview:['Live preview','Предпросмотр'], appearance:['Appearance','Оформление'],settings:['Settings','Настройки'],
 enabled:['Rich Presence','Активность Discord'], online:['Discord connected','Discord подключён'],offline:['Discord disconnected','Discord не подключён'],
 current:['Current presence','Текущая активность'], reconnect:['Reconnect Discord','Переподключить Discord'],quit:['Exit','Выход'],
 total:['Active time','Активное время'],days:['Active days','Активные дни'],streak:['Current streak','Текущая серия'],best:['Best streak','Рекордная серия'],
 top:['Top model','Лучшая модель'], first:['First use','Первое использование'], last:['Last use','Последнее использование'],
 unlocked:['Unlocked','Открыто'],locked:['Locked','Закрыто'],visible:['Visible','Видимые'],all:['All','Все'],global:['Global','Общие'],
 empty:['No activity yet','Пока нет активности'],nomodel:['Models appear after an agent request.','Модели появятся после запроса к агенту.'],
 name:['Name','Название'],short:['Short name','Сокращение'],description:['Description','Описание'],icon:['Icon','Иконка'],
 add:['New badge','Новая метка'], save:['Save','Сохранить'],cancel:['Cancel','Отмена'],edit:['Edit badge','Изменить метку'],
 up:['Move up','Выше'],down:['Move down','Ниже'],pin:['Pin badge','Закрепить'],unpin:['Unpin badge','Открепить'],remove:['Remove badge','Удалить метку'],
 hide:['Hide all','Скрыть все'],show:['Show all','Показать все'],language:['Language','Язык'], startup:['Start with Windows','Запускать с Windows'],
 startupHint:['Open Coding Presence in the tray on sign-in.','При входе в Windows открывать утилиту в трее.'],
 descriptions:['Show badge descriptions','Подсказки для меток'],descHint:['Summarize visible badges on the Discord app icon.','Показывать краткую расшифровку меток на иконке в Discord.'],
 notifications:['Achievement notifications','Уведомления о достижениях'],notifyHint:['Notify when an achievement is earned or leveled up.','Сообщать о новых достижениях и повышении уровня.'],
 auto:['Show new achievements','Показывать новые достижения'],autoHint:['Make newly earned badges visible automatically.','Автоматически показывать новые метки в Discord.'],
 categories:['Visible categories','Видимые категории'], graph:['Last 28 days','Последние 28 дней'], level:['Level','Уровень'],
 Personal:['Personal','Личные'],Model:['Model','Модели'],Activity:['Activity','Активность'],Streaks:['Streaks','Серии'],Milestones:['Milestones','Рубежи'],Special:['Special','Особые'],
 minimize:['Minimize','Свернуть'],max:['Maximize','Развернуть'],close:['Close','Закрыть'], loading:['Connecting…','Подключение…'],
 rpc:['The same fields sent to Discord.','Поля, которые утилита отправляет в Discord.'], guide:['Achievement guide','Справочник достижений'],
 noBadges:['No badges match this filter.','Нет меток с выбранным фильтром.'],
 challenge:['Next milestones','Ближайшие достижения'], grid:['Grid','Галерея'], list:['List','Список'], earned:['Earned','Получено'], condition:['Unlock condition','Условие получения'],
 community:['Community achievement statistics','Общая статистика достижений'],
 communityHint:['Automatically shares earned achievement IDs and a random installation ID.','Автоматически отправляет ID полученных достижений и случайный ID установки.'],
 communityEarned:['of participants earned this','участников получили'],
 communityModels:['of participants earned this on any model','участников получили на любой модели'],
 communityEmpty:['No community data yet','Пока нет данных участников'],
 communityUnavailable:['Community statistics unavailable','Общая статистика недоступна'],
 communityLoading:['Loading community statistics…','Загружаем общую статистику…']
};
const awardRu:Record<string,[string,string]> = {
 first:['Первые шаги','Первый день работы с агентом'],fire:['На волне','Работай с агентами несколько дней подряд'],
 loyal:['Преданность','Используй модель в разные дни'],dedicated:['Постоянство','Используй модель несколько дней подряд'],
 time:['Хранитель времени','Набирай часы активной работы'],diamond:['Алмаз','Проведи не менее 100 активных часов'],
 master:['Мастер','Проведи не менее 500 активных часов'],endless:['Бесконечность','Проведи не менее 1000 активных часов'],
 veteran:['Ветеран','Работай не менее 100 отдельных дней'],legend:['Легенда','Работай не менее 365 отдельных дней'],
 night:['Сова','Работай с полуночи до 05:00'],early:['Жаворонок','Работай с 05:00 до 08:00'],
 explorer:['Исследователь','Используй пять разных моделей'],top:['Лучшая модель','Модель с наибольшим активным временем'],
 anniversary:['Годовщина','Год с первого использования'],comeback:['Возвращение','Вернись после 14 дней перерыва'],
 power:['Продвинутый пользователь','Используй Codex и OpenCode']
};
const routeIcons={overview:LayoutGrid,models:Tag,badges:Diamond,stats:BarChart3,preview:Eye,appearance:Sun,settings:Settings};
const glyphs={heart:Heart,link:Link,flame:Flame,bolt:Zap,star:Star,orbit:Orbit,diamond:Diamond,crown:Crown,moon:Moon,sun:Sun,calendar:Calendar,infinity:Infinite,clock:Clock,master:Trophy,steps:Activity,top:Trophy,return:RefreshCw,power:Power};
const tray = new URLSearchParams(location.search).has('tray');
const win=getCurrentWindow();
function Glyph({name}:{name:string}){const Icon=glyphs[name as keyof typeof glyphs]??Tag;return <Icon size={17} strokeWidth={1.6}/>;}
function Tip({text,children}:{text:string;children:React.ReactNode}){return <span tabIndex={0} className="tip" data-tip={text}>{children}</span>;}
function Switch({value,label,toggle}:{value:boolean;label:string;toggle:()=>void}){return <button className="switch" aria-label={label} role="switch" aria-checked={value} onClick={toggle}><span/></button>;}
function Pick({value,options,change,label}:{value:string;options:[string,string][];change:(v:string)=>void;label:string}) {
 const [open,setOpen]=useState(false);
 const id=React.useId();
 return <div className="pick" onBlur={e=>{if(!e.currentTarget.contains(e.relatedTarget))setOpen(false);}}
 onKeyDown={e=>{if(e.key==='Escape'){e.stopPropagation();setOpen(false);} if(e.key==='ArrowDown'){e.preventDefault();if(!open)setOpen(true);requestAnimationFrame(()=>{const root=document.getElementById(id);const items=Array.from(root?.querySelectorAll('button')??[]);items[(items.indexOf(document.activeElement as HTMLButtonElement)+1)%items.length]?.focus();});} if(e.key==='ArrowUp'&&open){e.preventDefault();const items=Array.from(document.getElementById(id)?.querySelectorAll('button')??[]);items[(items.indexOf(document.activeElement as HTMLButtonElement)+items.length-1)%items.length]?.focus();}}}>
 <button className="choice" aria-label={label} aria-haspopup="listbox" aria-expanded={open} aria-controls={id} onClick={()=>setOpen(!open)}>{options.find(([key])=>key===value)?.[1]??label}<ChevronDown size={14}/></button>
 {open&&<div id={id} className="options" role="listbox">{options.map(([key,text])=><button type="button" key={key} role="option" aria-selected={key===value} onClick={()=>{change(key);setOpen(false);}}>{text}</button>)}</div>}</div>;
}
function App(){
 const [s,set]=useState<Snapshot>();const [page,setPage]=useState<Page>('overview');const [error,setError]=useState('');
 const [badgeView,setBadgeView]=useState(()=>localStorage.getItem('coding-presence.badge-view')==='list'?'list':'grid');
 const [awardKey,setAwardKey]=useState<string|null>(null);
 const [category,setCategory]=useState('all');
 const [model,setModel]=useState('');const [scope,setScope]=useState('');const [filter,setFilter]=useState('all');
 const scoped=s?.awards.filter(a=>(a.model??'')===scope)??[];
 const detail=page==='badges'?scoped.find(a=>a.key===awardKey):undefined;
 const sharedAwards=s&&[...new Set(s.awards.filter(a=>a.level>0&&!a.dynamic).map(a=>a.id))].sort().join(' ');
 const community=useCommunity(!tray,sharedAwards,!!detail&&!detail.dynamic);
 const [draft,setDraft]=useState<{index:number;badge:Badge}|null>(null);const [preset,setPreset]=useState('0');
 const t=(key:string)=>terms[key]?.[s?.language==='ru'?1:0]??key;
 const awardName=(a:Award)=>s?.language==='ru'?(awardRu[a.id]?.[0]??a.name):a.name;
 const awardHint=(a:Award)=>s?.language==='ru'?(awardRu[a.id]?.[1]??a.condition):a.condition;
 async function call(action:string,params:Record<string,unknown>={}){
  try{const next=await invoke<Snapshot>('engine',{request:{action,...params}});set(next);setError('');return true;}
  catch(e){setError(String(e));return false;}
 }
 useEffect(()=>{
  let stopped=false;let interval:ReturnType<typeof setInterval>|undefined;
  function refresh(){if(!stopped&&!document.hidden)void call('snapshot');}
  const unlisten=listen<Page>('navigate',event=>{if(pages.includes(event.payload))setPage(event.payload);refresh();});
  const focus=()=>refresh();
  const key=(e:KeyboardEvent)=>{if(tray&&e.key==='Escape')void win.hide();};
  refresh();interval=setInterval(refresh,2000);window.addEventListener('focus',focus);document.addEventListener('visibilitychange',focus);window.addEventListener('keydown',key);
  return()=>{stopped=true;clearInterval(interval);void unlisten.then(fn=>fn());window.removeEventListener('focus',focus);document.removeEventListener('visibilitychange',focus);window.removeEventListener('keydown',key);};
 },[]);
 useEffect(()=>{document.documentElement.lang=s?.language??'en';document.documentElement.classList.toggle('tray-root',tray);},[s?.language]);
 useEffect(()=>{
  if(!tray)void invoke<boolean>('sidebar_mica').then(enabled=>{
   document.documentElement.classList.toggle('mica',enabled);
  }).catch(()=>{});
 },[]);
 const ids=Object.keys(s?.Models??{});const id=ids.includes(model)?model:ids[0];const badges=id?s?.Personal[id]??[]:[];
 const settings=(key:string,value:boolean)=>void call('settings',{key,value:!value});
 const rowSwitch=(name:string,hint:string,value:boolean,fn:()=>void)=><div className="setting"><div><strong>{name}</strong>{hint&&<p>{hint}</p>}</div><Switch label={name} value={value} toggle={fn}/></div>;
 const icons=(Icon:typeof Tag,label:string,fn:()=>void)=><button className="icon-btn" title={label} aria-label={label} onClick={fn}><Icon size={16}/></button>;
 const nav=(next:Page)=>{if(tray)void invoke('open_page',{page:next});else{setPage(next);setDraft(null);}};
 const status=<span className={'connection '+(s?.connected?'on':'')}><i/>{t(s?.connected?'online':'offline')}</span>;
 const current=<div className="presence"><strong>{s?.activity?.name??t('empty')}</strong>{s?.activity?.details&&<p>{s.activity.details}</p>}{s?.activity?.state&&<small>{s.activity.state}</small>}</div>;
 const preview=<><div className="preview">{current}{s?.activity&&<Elapsed start={s.activity.timestamps.start}/>}</div>
 <div className="chips">{s?.badges.map((b,i)=><Tip key={i} text={b.Hint??b.Description}><AchievementIcon symbol={b.Icon}/>{b.Name}</Tip>)}</div></>;
 if(tray)return <div className="tray"><header><img src={mark}/><div><strong>Coding Presence</strong>{status}</div></header>
   {rowSwitch(t('enabled'),'',!!s?.enabled,()=>void call('toggle'))}
   <div className="tray-group">{(['models','badges','stats','appearance'] as Page[]).map(p=>{const Icon=routeIcons[p];return <button key={p} onClick={()=>nav(p)}><Icon size={16}/>{t(p)}{p==='badges'&&<small>{s?.awards.filter(a=>a.level>0).length??0}</small>}</button>;})}</div>
   <div className="tray-current"><label>{t('current')}</label>{current}</div>
   <div className="tray-group"><button onClick={()=>nav('settings')}><Settings size={16}/>{t('settings')}</button><button onClick={()=>void call('reconnect')}><RefreshCw size={16}/>{t('reconnect')}</button><button onClick={()=>void invoke('exit_app')}><Power size={16}/>{t('quit')}</button></div>{error&&<small role="alert">{error}</small>}</div>;
 const unlocked=scoped.filter(a=>a.level>0).length;
 const rarity=(a:Award)=>['legend','endless'].includes(a.id)?3:['master','veteran','anniversary'].includes(a.id)?2:['diamond','dedicated','power','comeback'].includes(a.id)?1:0;
 const selected=scoped.filter(a=>(category==='all'||category===a.category) && (filter==='all'||(filter==='unlocked'&&a.level>0)||(filter==='locked'&&!a.level)||(filter==='visible'&&a.level>0&&a.visible&&!s?.Hidden.includes(a.category)))).sort((a,b)=>Number(b.pinned)-Number(a.pinned)||a.order-b.order);
 const awardRow=(a:Award,controls=true)=><article key={a.key} className={'entry '+(!a.level?'locked':'')}><div className="symbol"><AchievementIcon id={a.id}/></div><div className="entry-copy"><strong>{awardName(a)}</strong><p>{awardHint(a)}</p><div className="progress"><progress aria-label={awardName(a)} max={a.target} value={Math.min(a.progress,a.target)}/><small>{a.progress} / {a.target}{a.level>0?' · '+t('level')+' '+a.level:''}{a.earned?' · '+a.earned:''}</small></div></div>{controls&&<div className="actions">{a.level>0?<><Switch value={a.visible} label={awardName(a)} toggle={()=>void call('award',{model:scope,key:a.key,field:'visible',value:!a.visible})}/>{icons(Pin,t(a.pinned?'unpin':'pin'),()=>void call('award',{model:scope,key:a.key,field:'pinned',value:!a.pinned}))}{icons(ArrowUp,t('up'),()=>void call('award',{model:scope,key:a.key,field:'move',value:false}))}{icons(ArrowDown,t('down'),()=>void call('award',{model:scope,key:a.key,field:'move',value:true}))}</>:<Lock size={15}/>}</div>}</article>;
 const metrics=(u:Usage)=><div className="metrics">{[[t('total'),hours(u.seconds)],[t('days'),u.days],[t('streak'),u.current],[t('best'),u.record]].map(([label,value])=><div key={label}><label>{label}</label><strong>{value}</strong></div>)}</div>;
 const mutate=(index:number,badge:Badge)=>call('personal',{model:id,index,badge});
 return <div className="shell">
 <div className="titlebar" data-tauri-drag-region><img src={mark} data-tauri-drag-region/><span data-tauri-drag-region>Coding Presence</span><div className="window-actions">{icons(Minus,t('minimize'),()=>void win.minimize())}{icons(Maximize,t('max'),()=>void win.toggleMaximize())}{icons(X,t('close'),()=>void win.hide())}</div></div>
 <div className="workspace"><aside><nav>{pages.map(p=>{const Icon=routeIcons[p];return <button key={p} aria-current={page===p?'page':undefined} onClick={()=>nav(p)}><Icon size={17}/>{t(p)}</button>;})}</nav></aside>
 <main key={page}><h1>{t(page)}</h1>{error&&<div className="error" role="alert">{error}</div>}{!s?<p>{t('loading')}</p>:<>
 {page==='overview'&&<>{metrics(s.total)}<h2>{t('current')}</h2>{preview}<h2>{t('challenge')}</h2><section>{s.awards.filter(a=>!a.model&&!a.level).sort((a,b)=>b.progress/b.target-a.progress/a.target).slice(0,3).map(a=>awardRow(a,false))}</section></>}
 {page==='models'&&<>{!id?<p>{t('nomodel')}</p>:<><div className="toolbar"><Pick value={id} options={ids.map(k=>[k,s.Models[k]])} change={k=>{setModel(k);setDraft(null);}} label={t('models')}/><Pick value={preset} options={s.presets.map((x,i)=>[String(i),x])} change={setPreset} label={t('add')}/><button className="primary" onClick={()=>setDraft({index:-1,badge:{Name:s.presets[Number(preset)]??'',Short:s.presets[Number(preset)]??'',Description:'',Icon:s.icons[Number(preset)]??'heart',Order:badges.length,Visible:true,Pinned:false}})}><Plus size={15}/>{t('add')}</button></div>
 {draft&&<form className="editor" onSubmit={async e=>{e.preventDefault();if(await mutate(draft.index,draft.badge))setDraft(null);}}><div className="fields">{(['Name','Short','Description'] as const).map((field,i)=><label key={field}>{t(['name','short','description'][i])}<input required={i<2} maxLength={i===2?200:48} value={draft.badge[field]} onChange={e=>setDraft({...draft,badge:{...draft.badge,[field]:e.target.value}})}/></label>)}</div><div className="toolbar"><Glyph name={draft.badge.Icon}/><Pick value={draft.badge.Icon} options={s.icons.map(x=>[x,x])} change={Icon=>setDraft({...draft,badge:{...draft.badge,Icon}})} label={t('icon')}/><button type="submit" className="primary">{t('save')}</button><button type="button" onClick={()=>setDraft(null)}>{t('cancel')}</button></div></form>}
 <section>{badges.map((b,i)=>({b,i})).sort((a,b)=>a.b.Order-b.b.Order).map(({b,i})=><article key={i} className="entry"><div className="symbol"><Glyph name={b.Icon}/></div><div className="entry-copy"><Tip text={b.Description||b.Name}><strong>{b.Name}</strong></Tip><p>{b.Short}{b.Description?' · '+b.Description:''}</p></div><div className="actions"><Switch label={b.Name} value={b.Visible} toggle={()=>void mutate(i,{...b,Visible:!b.Visible})}/>{icons(Pin,t(b.Pinned?'unpin':'pin'),()=>void mutate(i,{...b,Pinned:!b.Pinned}))}{icons(ArrowUp,t('up'),()=>void call('personalMove',{model:id,index:i,down:false}))}{icons(ArrowDown,t('down'),()=>void call('personalMove',{model:id,index:i,down:true}))}<button onClick={()=>setDraft({index:i,badge:b})}>{t('edit')}</button>{icons(Trash2,t('remove'),()=>void call('personal',{model:id,index:i,remove:true}))}</div></article>)}</section></>}</>}
 {page==='badges'&&<><div className="toolbar"><Pick value={scope} options={[[ '',t('global')],...ids.map(k=>[k,s.Models[k]] as [string,string])]} change={value=>{setScope(value);setCategory('all');setAwardKey(null);}} label={t('global')}/><Pick value={category} options={ [['all',t('all')],...Array.from(new Set(scoped.map(a=>a.category))).map(c=>[c,t(c)] as [string,string])] } change={setCategory} label={t('categories')}/><div className="tabs" role="group" aria-label={t('badges')}>{['all','unlocked','locked','visible'].map(f=><button key={f} aria-pressed={f===filter} onClick={()=>setFilter(f)}>{t(f)}</button>)}</div><button onClick={()=>void call('awardAll',{model:scope,value:true})}>{t('show')}</button><button onClick={()=>void call('awardAll',{model:scope,value:false})}>{t('hide')}</button></div><div className="collection-head"><div className="collection-total"><strong>{unlocked} / {scoped.length}</strong><span>{t('unlocked')}</span><progress aria-label={t('unlocked')} max={Math.max(1,scoped.length)} value={unlocked}/></div>
 <div className="tabs" role="group" aria-label={t('badges')}>{['grid','list'].map(view=><button key={view} aria-pressed={view===badgeView} onClick={()=>{setBadgeView(view);localStorage.setItem('coding-presence.badge-view',view);}}>{t(view)}</button>)}</div></div>
 {!selected.length?<p>{t('noBadges')}</p>:badgeView==='list'?<section>{selected.map(a=>awardRow(a))}</section>:<div className="achievement-grid">{selected.map(a=><button className={'achievement-card '+(a.level?'unlocked':'locked')} key={a.key} onClick={()=>setAwardKey(a.key)}>
 <AchievementEmblem id={a.id} level={a.level} rarity={rarity(a)}/>
 <strong>{awardName(a)}</strong><span>{awardHint(a)}</span><progress aria-label={awardName(a)} max={a.target} value={Math.min(a.progress,a.target)}/>
 <small>{a.level?t('level')+' '+a.level:t('locked')} · {a.progress}/{a.target}</small>
 </button>)}</div>}
 {detail&&<AchievementDetails title={t('close')} close={()=>setAwardKey(null)}>
 <AchievementEmblem id={detail.id} level={detail.level} rarity={rarity(detail)}/>
 <h2>{awardName(detail)}</h2><p>{t(detail.category)} · {detail.level?t('level')+' '+detail.level:t('locked')}</p>
 <div className="sheet-condition"><strong>{t('condition')}</strong><p>{awardHint(detail)}</p></div>
 <div className="progress"><progress aria-label={awardName(detail)} max={detail.target} value={Math.min(detail.progress,detail.target)}/><small>{detail.progress} / {detail.target}</small></div>
 {!detail.dynamic&&<div className="community-stat" aria-live="polite">
 {community.totals&&community.totals.participants>0?<><strong>{communityPercent(community.totals.earned[detail.id]??0,community.totals.participants,s.language)}</strong>{t(detail.model?'communityModels':'communityEarned')}</>:t(community.loading?'communityLoading':community.totals?'communityEmpty':'communityUnavailable')}
 </div>}
 {detail.earned&&<p>{t('earned')} · {detail.earned}</p>}
 {detail.level>0&&<div className="actions sheet-actions"><Switch label={t('visible')} value={detail.visible} toggle={()=>void call('award',{model:scope,key:detail.key,field:'visible',value:!detail.visible})}/><span>{t('visible')}</span>{icons(Pin,t(detail.pinned?'unpin':'pin'),()=>void call('award',{model:scope,key:detail.key,field:'pinned',value:!detail.pinned}))}{icons(ArrowUp,t('up'),()=>void call('award',{model:scope,key:detail.key,field:'move',value:false}))}{icons(ArrowDown,t('down'),()=>void call('award',{model:scope,key:detail.key,field:'move',value:true}))}</div>}
 </AchievementDetails>}</>}
 {page==='stats'&&<>{metrics(s.total)}<div className="metadata"><span>{t('first')} <b>{s.total.first??'—'}</b></span><span>{t('last')} <b>{s.total.last??'—'}</b></span><span>{t('top')} <b>{s.top??'—'}</b></span></div><h2>{t('graph')}</h2><div className="graph">{s.total.graph.map(d=><Tip text={d.date+' · '+hours(d.seconds)} key={d.date}><i style={{height:Math.max(3,76*d.seconds/Math.max(1,...s.total.graph.map(x=>x.seconds)) )}}/></Tip>)}</div><h2>{t('total')}</h2><section>{Object.entries({Codex:s.codex,OpenCode:s.openCode,...Object.fromEntries(ids.map(k=>[s.Models[k],s.perModel[k]]))}).map(([name,u])=><article className="entry" key={name}><Clock size={17}/><div className="entry-copy"><strong>{name}</strong><p>{t('days')}: {u.days} · {t('streak')}: {u.current} · {t('best')}: {u.record}</p></div><b>{hours(u.seconds)}</b></article>)}</section></>}
 {page==='preview'&&<><p>{t('rpc')}</p>{preview}<button className="guide-button" title={t('guide')} onClick={()=>void call('openGuide')}>Info</button></>}
 {page==='appearance'&&<><section>{rowSwitch(t('descriptions'),t('descHint'),s.Descriptions,()=>settings('descriptions',s.Descriptions))}</section></>}
 {page==='settings'&&<><section>{rowSwitch(t('enabled'),'',s.enabled,()=>void call('toggle'))}{rowSwitch(t('startup'),t('startupHint'),s.startup,()=>void call('startup',{value:!s.startup}))}{rowSwitch(t('notifications'),t('notifyHint'),s.Notifications,()=>settings('notifications',s.Notifications))}{rowSwitch(t('auto'),t('autoHint'),s.AutoShow,()=>settings('autoShow',s.AutoShow))}<div className="setting"><div><strong>{t('community')}</strong><p>{t('communityHint')}</p></div></div><div className="setting"><strong>{t('language')}</strong><Pick value={s.language} options={ [['en','English'],['ru','Русский']] } change={value=>void call('language',{value})} label={t('language')}/></div></section><h2>{t('categories')}</h2><section>{['Personal','Model','Activity','Streaks','Milestones','Special'].map(key=><React.Fragment key={key}>{rowSwitch(t(key),'',!s.Hidden.includes(key),()=>void call('category',{key,value:s.Hidden.includes(key)}))}</React.Fragment>)}</section></>}
 </>}</main></div></div>;
}
function hours(seconds:number){return Intl.NumberFormat(undefined,{maximumFractionDigits:1}).format(seconds/3600)+' h';}
function Elapsed({start}:{start:number}){
 const [now,set]=useState(Date.now());
 useEffect(()=>{const timer=setInterval(()=>{if(!document.hidden)set(Date.now());},1000);return()=>clearInterval(timer);},[]);
 const elapsed=Math.max(0,Math.floor(now/1000)-start);
 return <small className="elapsed"><Clock size={14}/>{[Math.floor(elapsed/3600),Math.floor(elapsed/60)%60,elapsed%60].map(n=>String(n).padStart(2,'0')).join(':')}</small>;
}
createRoot(document.getElementById('root')!).render(<App/>);
