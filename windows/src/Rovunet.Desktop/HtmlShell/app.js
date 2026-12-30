(() => {
  'use strict';
  const app = document.getElementById('app');
  const NS = 'http://www.w3.org/2000/svg';
  const paths = {
    power:'M12 2v9 M6 5a9 9 0 1 0 12 0', plus:'M12 2v20 M2 12h20',
    more:'M12 3v1 M12 11v1 M12 19v1', edit:'M2 18 16 4l4 4L6 22H2z M14 6l4 4',
    trash:'M4 6h16 M8 6V3h8v3 M6 6v15h12V6 M10 10v7 M14 10v7',
    layers:'m2 7 10-6 10 6-10 6z M2 12l10 6 10-6 M2 17l10 6 10-6',
    check:'M4 5h16v15H4z M8 2v6 M16 2v6 M8 13l3 3 6-6',
    stop:'M5 5h14v14H5z', up:'m4 16 8-8 8 8', down:'m4 8 8 8 8-8',
    search:'M10 2a8 8 0 1 0 0 16 8 8 0 1 0 0-16 M16 16l7 7',
    shield:'M12 2 3 6v6c0 5 4 8 9 10 5-2 9-5 9-10V6z M8 12l3 3 5-6', speed:'M4 19a9 9 0 1 1 16 0H4 M12 14l5-5',
    settings:'M4 6h16 M4 12h16 M4 18h16 M8 3v6 M16 9v6 M10 15v6'
  };
  let model = null, currentPage = '', lastBody = '', lastPopup = '', fieldTimers = new Map();
  let lastBase = '', lastHeader = '', lastNavigation = '', popupNode = null, popupSignature = '';
  let hostFocused = false, motion = true;
  const pressedPointers=new Set();let deferredModel=null;
  const send = (command, id = '', value = '') => window.chrome?.webview?.postMessage({command, id:String(id), value:String(value)});
  // Accent colours come with the model, because every visual token is a CSS
  // variable. They are written on <body> — the element the theme blocks target —
  // so no theme (amoled included) can shadow them. High contrast keeps the
  // system Highlight colour instead.
  function accent(data){
    const body=document.body.style,palette=data&&data.accent;
    if(!palette){return;}
    for(const name of ['--accent','--group','--accent-soft','--accent-ring'])body.removeProperty(name);
    if(data.theme==='contrast'){return;}
    const dark=data.theme==='dark'||data.theme==='amoled';
    body.setProperty('--accent',dark?palette.dark:palette.light);
    body.setProperty('--group',dark?palette.groupDark:palette.groupLight);
    body.setProperty('--accent-soft',dark?palette.softDark:palette.softLight);
    body.setProperty('--accent-ring',dark?palette.ringDark:palette.ringLight);
  }
  // Live counters must not remove the button between pointer-down and click.
  document.addEventListener('pointerdown',event=>pressedPointers.add(event.pointerId),true);
  function releasePointer(event){pressedPointers.delete(event.pointerId);setTimeout(()=>{if(!pressedPointers.size&&deferredModel){const next=deferredModel;deferredModel=null;render(next);}},0);}
  document.addEventListener('pointerup',releasePointer,true);document.addEventListener('pointercancel',releasePointer,true);
  window.addEventListener('blur',()=>{pressedPointers.clear();if(deferredModel){const next=deferredModel;deferredModel=null;render(next);}});
  function el(tag, className='', text) {
    const node=document.createElement(tag); if(className)node.className=className;
    if(text!==undefined&&text!==null)node.textContent=String(text); return node;
  }
  function icon(name, path, filled=false, viewbox='0 0 24 24') {
    const svg=document.createElementNS(NS,'svg'); svg.setAttribute('viewBox',viewbox);svg.setAttribute('aria-hidden','true');
    const shape=document.createElementNS(NS,'path');shape.setAttribute('d',(path||paths[name]||paths.more).replace(/^F[01]\s*/,''));
    shape.setAttribute('fill',filled?'currentColor':'none');shape.setAttribute('fill-rule','evenodd');shape.setAttribute('stroke',filled?'none':'currentColor');shape.setAttribute('stroke-width','1.7');shape.setAttribute('stroke-linecap','round');shape.setAttribute('stroke-linejoin','round');svg.append(shape);return svg;
  }
  function brand() {
    const node=el('div','brand');node.append(icon('', 'M4 0H329C416 0 466 57 466 148C466 238 416 296 334 296L476 482H317L178 296H129V482H2Z M127 101H333V201H127Z M0 516H476V534H0Z',true,'0 0 476 534'),el('span','','ovunet'));return node;
  }
  function button(label, action, image, className='') {
    const node=el('button',className);node.type='button';node.setAttribute('aria-label',label);node.title=label;node.addEventListener('click',event=>{event.stopPropagation();flushFields();action(event);});
    if(image)node.append(icon(image));return node;
  }
  function roll(text, className='', dir='auto') {
    const node=el('div','roll '+className);node.dir=dir;
    // One line, duplicated only as decorative ink for a seamless loop. The
    // accessible name stays the single real text, so nothing is read twice.
    const track=el('div','roll-track');track.append(el('span','',text));track.setAttribute('aria-hidden','true');
    node.setAttribute('aria-label',String(text??''));
    node.append(track);return node;
  }
  function measureRolls(targets) {
    const started=performance.now();
    // Read every width first, then write: one layout pass instead of one per
    // label. A collection with many rows used to stall while it opened.
    const nodes=targets||[...app.querySelectorAll('.roll')];
    const measured=nodes.map(node=>{
      const track=node.firstElementChild,span=track?.firstElementChild;if(!span)return null;
      // Measure the visible line only; the repeat is inert duplicated ink.
      const range=document.createRange();range.selectNodeContents(span);
      const content=Math.max(0,Math.round(range.getBoundingClientRect().width)||span.scrollWidth);
      return [content,Math.max(0,content-node.clientWidth),node.dir==='rtl'||getComputedStyle(node).direction==='rtl'];
    });
    // Every layout read happens above this point; only writes follow it.
    const header=targets?null:app.querySelector('.topbar'),first=header?.querySelector('.top-slot'),last=header?.querySelector('.top-slot.end'),flags=header?.querySelector('.flags');
    const split=first&&last&&flags?header.clientWidth<2*Math.max(first.scrollWidth,last.scrollWidth)+flags.scrollWidth+25:null;
    const footer=targets?null:app.querySelector('.footer'),content=app.querySelector('.content'),footerHeight=footer?footer.offsetHeight+'px':null;
    nodes.forEach((node,index)=>{
      const value=measured[index];if(!value)return;
      const [width,excess,rtl]=value,overflow=String(excess>2);
      // The line leaves the box toward its reading origin and keeps going: Latin
      // slides left, Persian slides right. The repeat copy lands exactly where
      // the first copy started, so the loop is seamless instead of bouncing back.
      const travel=(rtl?width+32:-(width+32))+'px';
      const duration=Math.max(3,(width+32)/24).toFixed(2)+'s';
      if(node.dataset.overflow!==overflow)node.dataset.overflow=overflow;
      const track=node.firstElementChild;
      if(overflow==='true'){
        const repeat=track.firstElementChild.textContent??'';
        if(track.dataset.repeat!==repeat)track.dataset.repeat=repeat;
      }else if(track.dataset.repeat)delete track.dataset.repeat;
      if(node.style.getPropertyValue('--travel')!==travel){node.style.setProperty('--travel',travel);track.style.setProperty('--travel',travel);}
      if(node.style.getPropertyValue('--duration')!==duration){node.style.setProperty('--duration',duration);track.style.setProperty('--duration',duration);}
    });
    if(split!==null)header.classList.toggle('split',split);
    if(content&&footerHeight&&content.style.getPropertyValue('--footer-height')!==footerHeight)content.style.setProperty('--footer-height',footerHeight);
    window.__perf41=Object.assign(window.__perf41||{}, {measureMs:Math.round(performance.now()-started),rolls:nodes.length});
  }
  function activity() {document.body.classList.toggle('active',hostFocused&&motion&&!document.hidden&&document.hasFocus());document.body.classList.toggle('motion-off',!motion);}
  window.addEventListener('focus',activity);window.addEventListener('blur',activity);document.addEventListener('visibilitychange',activity);
  let measureTimer=0;
  function scheduleMeasure(){clearTimeout(measureTimer);measureTimer=setTimeout(()=>requestAnimationFrame(()=>measureRolls()),100);}
  const sizeObserver=new ResizeObserver(scheduleMeasure);sizeObserver.observe(app);
  function fieldSend(id,value,immediate=false) {
    id=String(id);
    clearTimeout(fieldTimers.get(id)?.timer);if(immediate){fieldTimers.delete(id);send('native',id,value);return;}
    const entry={value,timer:0};entry.timer=setTimeout(()=>{fieldTimers.delete(id);send('native',id,value);},160);fieldTimers.set(id,entry);
  }
  // Commit the last keystroke before Save/navigation, including touch and
  // keyboard activation that may not blur the input first.
  function flushFields() {for(const [id,entry] of fieldTimers){clearTimeout(entry.timer);fieldTimers.delete(id);send('native',id,entry.value);}}
  function native(node) {
    if(!node)return document.createTextNode('');
    if(node.kind==='brand')return brand();
    let result;
    switch(node.kind){
      case 'toolbar':{
        result=el('header','n-toolbar');const children=node.children||[];if(children[0])result.append(native(children[0]));
        const title=el('div','page-title');title.setAttribute('role','heading');title.setAttribute('aria-level','1');children.filter(child=>child?.kind!=='button').forEach(child=>title.append(child.kind==='text'?roll(child.text):native(child)));result.append(title);
        const actions=el('div','page-actions');children.slice(1).filter(child=>child?.kind==='button').forEach(child=>actions.append(native(child)));result.append(actions);
        const tools=children.slice(1).filter(child=>child?.kind==='button');
        if(tools.length===1&&(tools[0].icon||tools[0].children?.some(c=>c?.kind==='icon')))result.dataset.singleAction='true';
        break;
      }
      case 'tabs':{
        result=el('section','n-stack');const bar=el('div','n-tabs');bar.setAttribute('role','tablist');(node.options||[]).forEach((label,index)=>{const tab=button(label,()=>send('native',node.id,index),'','n-button');tab.disabled=node.enabled===false;tab.textContent=label;tab.setAttribute('role','tab');tab.dataset.tabGroup=String(node.id);
          tab.tabIndex=index===node.value||node.value<0&&index===0?0:-1;
          tab.addEventListener('keydown',event=>{
            const tabs=Array.from(bar.children),rtl=getComputedStyle(bar).direction==='rtl';
            const step=event.key==='ArrowRight'?(rtl?-1:1):event.key==='ArrowLeft'?(rtl?1:-1):0;
            const next=step?(index+step+tabs.length)%tabs.length:event.key==='Home'?0:event.key==='End'?tabs.length-1:-1;
            if(next<0)return;
            event.preventDefault();tabs[next].focus();tabs[next].click();
          });
          tab.setAttribute('aria-selected',String(index===node.value));bar.append(tab);});result.append(bar);(node.children||[]).forEach(child=>result.append(native(child)));break;
      }
      case 'text':result=node.nowrap?roll(node.text,'n-text',node.direction||'auto'):el('span','n-text',node.text);if(node.size)result.style.fontSize=node.size+'px';if(node.weight)result.style.fontWeight=node.weight;break;
      case 'marquee':result=el('div','roll');{const track=el('div','roll-track'),span=el('span');(node.children||[]).forEach(child=>span.append(native(child)));track.append(span);track.setAttribute('aria-hidden','true');result.setAttribute('aria-label',span.textContent??'');result.append(track);}break;
      case 'icon':result=icon('',node.path,node.filled,node.viewbox);result.classList.add('n-icon');break;
      case 'image':result=el('img','n-image');result.src=node.image;result.alt='';if(node.width)result.style.width=node.width+'px';break;
      case 'input':case 'password':{
        result=el(node.multiline?'textarea':'input','n-input');if(result.tagName==='INPUT')result.type=node.kind==='password'?'password':'text';
        result.value=node.value||'';result.disabled=node.enabled===false;result.readOnly=!!node.readonly;result.autocomplete='off';result.spellcheck=false;
        result.dataset.field=String(node.id);result.addEventListener('input',()=>fieldSend(node.id,result.value));result.addEventListener('change',()=>fieldSend(node.id,result.value,true));break;
      }
      case 'select':{
        result=el('select','n-select');
        if(node.chainLayer)result.dataset.chainLayer='true';
        const countries=node.countries&&CSS.supports('appearance','base-select');
        if(countries){
          result.classList.add('country-select');
          const face=el('button');
          face.append(el('selectedcontent'));
          result.append(face);
        }
        (node.options||[]).forEach((label,index)=>{
          const option=el('option','',countries?undefined:label);
          option.value=String(index);
          const flag=countries?countryImage(node.countries[index]):null;
          if(flag)option.append(flag);
          if(countries)option.append(el('span','',label));
          result.append(option);
        });
        result.selectedIndex=node.value;result.disabled=node.enabled===false;result.dataset.field=String(node.id);
        result.addEventListener('change',()=>send('native',node.id,result.selectedIndex));
        break;
      }
      case 'scan-list':{
        result=el('div','n-stack scan-list');(node.rows||[]).forEach(entry=>{const row=el('label','scan-result n-surface n-row');const check=el('input');check.dataset.scanKey=node.id+':'+entry.address;check.type='checkbox';check.checked=entry.selected;check.disabled=!entry.enabled;check.addEventListener('change',()=>send('scan-select',node.id,check.checked+'|'+entry.address));const copy=el('div','n-stack');copy.append(roll(entry.address,'profile-name','ltr'));const ping=el('small','',entry.transport+' · '+entry.ping+' · '+entry.checks);ping.style.color=entry.pingColor;const description=roll(entry.description,'profile-result');description.style.color=entry.color;copy.append(ping,description);row.append(check,copy);result.append(row);});
        const size=node.pageSize||150;
        result.dataset.scanPage=node.id+':'+node.offset;
        if(node.total>size){
          const paging=el('div','scan-paging');paging.dir='ltr';
          const range=start=>(start+1)+'–'+Math.min(node.total,start+size)+' / '+node.total;
          for(const delta of [-size,size]){
            const start=node.offset+delta, valid=start>=0&&start<node.total;
            const key=delta<0?'‹':'›';
            const move=button(valid?range(start):key,()=>send('scan-page',node.id,start));
            move.textContent=key;move.disabled=!valid;
            if(delta>0)paging.append(el('span','',range(node.offset)));
            paging.append(move);
          }
          result.append(paging);
        }
        break;
      }
      case 'check':case 'radio':{
        result=el('label','n-'+node.kind);const input=el('input');input.type=node.kind==='radio'?'radio':'checkbox';input.dataset.field=String(node.id);input.checked=!!node.checked;input.disabled=node.enabled===false;input.addEventListener('change',()=>send('native',node.id,input.checked));result.append(input);(node.children||[]).forEach(child=>result.append(native(child)));break;
      }
      case 'button':result=button(node.label||'',()=>send('native',node.id),'','n-button'+(node.danger?' danger':'')+(node.swatch?' swatch':''));result.disabled=node.enabled===false;result.dataset.native=String(node.id);if(node.swatch)result.style.setProperty('--swatch',node.swatch);if(node.swatch&&node.selected)result.setAttribute('aria-selected','true');if(node.choice||node.swatch||node.selected)result.setAttribute('aria-pressed',String(!!node.selected));
        if(node.protocolChoice)result.dataset.protocol='true';
        if(node.icon)result.append(icon('',node.icon));(node.children||[]).forEach(child=>result.append(native(child)));break;
      case 'field':{
        result=el('div','n-field');const label=el('label','',node.label);result.append(label);
        (node.children||[]).forEach(child=>result.append(native(child)));
        const input=result.querySelector('input,textarea,select');
        if(input?.dataset.field){input.id='rv-field-'+input.dataset.field;label.htmlFor=input.id;}
        break;
      }
      case 'progress':result=el('progress','n-progress');result.max=node.max;result.value=node.value;result.setAttribute('aria-label',model?.strings?.MORE||'Progress');break;
      case 'slider':result=el('input');result.type='range';result.dataset.field=String(node.id);result.disabled=node.enabled===false;result.min=node.min;result.max=node.max;result.value=node.value;result.addEventListener('change',()=>send('native',node.id,result.value));break;
      case 'expander':result=el('details','n-expander');result.open=node.checked;{const summary=el('summary','',node.label);summary.setAttribute('aria-disabled',String(node.enabled===false));summary.addEventListener('click',event=>{if(node.enabled===false)event.preventDefault();});result.append(summary);}(node.children||[]).forEach(child=>result.append(native(child)));result.addEventListener('toggle',()=>{if(node.enabled!==false&&result.open!==node.checked)send('native',node.id,result.open);});break;
      default:result=el('div','n-'+node.kind);if(node.kind==='grid'){result.style.gridTemplateColumns=node.columns;if(node.uniform)result.dataset.uniform='true';}(node.children||[]).forEach(child=>{if(child){const item=native(child);if(node.kind==='grid'&&item.style){item.style.gridColumn=(child.column+1)+' / span '+(child.colspan||1);item.style.gridRow=(child.row+1)+' / span '+(child.rowspan||1);}result.append(item);}});
    }
    if(node.caption&&['input','password','select','slider'].includes(node.kind))result.setAttribute('aria-label',node.caption);
    if(result.style){if(node.color&&node.color!=='inherit')result.style.color=node.color;if(node.direction)result.dir=node.direction;if(Number.isFinite(node.width)&&!['input','password','select','image'].includes(node.kind))result.style.width=node.width+'px';}
    return result;
  }
  const positions=new Map();
  let popupReturn=null;
  function remember(key,scroll,focus){
    if(!scroll||!key)return;
    const scans=new Map();
    for(const n of scroll.querySelectorAll('[data-scan-page]'))scans.set(n.dataset.scanPage,n.scrollTop);
    positions.set(key,{depth:Number(scroll.dataset.depth||0),scans,top:scroll.scrollTop,action:focus?.dataset?.native,profile:focus?.dataset?.profile});
  }
  function restore(key,depth){
    const value=positions.get(key);
    for(const [k,v] of positions)if(v.depth>=depth)positions.delete(k);
    return value;
  }
  function pageSection(data,query){
    const split=el('div','page-split'),page=el('div','page-scroll'),body=el('div','native-page');
    page.dataset.depth=String(data.depth);body.append(native(data.page));page.append(body);split.append(page);
    const entries=[];
    // Index structural captions only. Do not copy form values into the navigation area.
    for(const n of body.querySelectorAll('.n-field,.n-check,.n-radio,.n-expander>summary,[data-protocol],.n-select')){
      if(n.matches('select')&&n.closest('.n-field'))continue;
      const target=n.matches('label,.n-field')?n.querySelector('input,textarea,select'):n;
      if(!target||target.disabled)continue;
      const label=n.matches('.n-field')?n.querySelector('label')?.textContent:n.matches('summary')?n.textContent:n.matches('label')?n.querySelector('.n-text,.roll')?.textContent:n.getAttribute('aria-label');
      if(label?.trim())entries.push({target,label:label.trim()});
    }
    if(entries.length<3)return split;
    const index=el('aside','page-index'),filter=el('input','index-query'),list=el('div','index-list');
    const empty=el('p','muted',data.strings.NO_MATCHES);
    split.classList.add('indexed');filter.type='search';filter.autocomplete='off';
    filter.placeholder=data.strings.PAGE_JUMP;filter.setAttribute('aria-label',filter.placeholder);
    filter.value=query;empty.setAttribute('role','status');
    const counts=new Map(),seen=new Map();
    for(const {label} of entries)counts.set(label,(counts.get(label)||0)+1);
    for(const {label,target} of entries){
      const i=(seen.get(label)||0)+1;seen.set(label,i);
      const caption=counts.get(label)>1?label+' · '+i:label;
      const link=button(caption,()=>{target.focus({preventScroll:true});target.scrollIntoView({block:'center',inline:'nearest'});},'','index-link');
      link.textContent=caption;link.dir='auto';list.append(link);
    }
    function apply(){
      const q=filter.value.trim().normalize('NFKC').toLowerCase();let visible=0;
      for(const row of list.children){
        row.hidden=!row.textContent.normalize('NFKC').toLowerCase().includes(q);
        if(!row.hidden)visible++;
      }
      empty.hidden=visible!==0;
    }
    filter.addEventListener('input',apply);
    filter.addEventListener('keydown',e=>{
      if(e.key==='Escape'&&filter.value){e.preventDefault();filter.value='';apply();}
      if(e.key==='Enter'){e.preventDefault();list.querySelector('button:not([hidden])')?.click();}
    });
    apply();index.append(filter,list,empty);split.append(index);return split;
  }
  function header(data) {
    const bar=el('header','topbar'),leading=el('div','top-slot'),trailing=el('div','top-slot end');
    bar.dataset.design='review02';leading.append(el('div','brand','Rovunet'));trailing.append(native(data.header.actions));bar.append(leading,trailing);return bar;
  }
  // The host chooses the country. Never build paths from profile names or URLs.
  function countryImage(code) {
    if(typeof code!=='string'||!/^[A-Za-z]{2}$/.test(code))return null;
    const image=el('img','country-flag');
    image.alt='';image.draggable=false;
    image.addEventListener('error',()=>image.replaceWith(el('bdi','flag-fallback',code.toUpperCase())),{once:true});
    image.src='country-flags/'+code.toLowerCase()+'.png';
    return image;
  }
  let countryLanguage, countryNames;
  function localizedCountry(code) {
    try {
      const language=document.documentElement.lang||'en';
      if(countryLanguage!==language){
        countryNames=new Intl.DisplayNames([language],{type:'region',fallback:'none'});
        countryLanguage=language;
      }
      return countryNames?.of(code.toUpperCase())||'';
    } catch { return ''; }
  }
  function countryLine(code,content,title='') {
    const flag=countryImage(code);
    if(!flag)return content;
    const line=el('div','country-line'),name=localizedCountry(code);
    flag.alt=name;
    if(content.classList.contains('muted')&&name&&!content.textContent.includes(name)){
      const span=content.querySelector('.roll-track > span');
      if(span){span.textContent+=' · '+name;content.setAttribute('aria-label',span.textContent);}
    }
    line.append(flag,content);
    if(name&&!content.classList.contains("muted")&&!title.toLocaleLowerCase().includes(name.toLocaleLowerCase())&&!content.textContent.includes(name)){
      const label=el('bdi','country-caption',name);
      label.title=name;line.append(label);
    }
    return line;
  }
  function profile(item,data) {
    const row=el('article','profile'+(item.selected?' selected':'')+(item.active?' active':''));row.dataset.profile=item.id;row.tabIndex=0;row.setAttribute('role','button');row.setAttribute('aria-pressed',String(item.selected));row.addEventListener('click',()=>send('profile',item.id));row.addEventListener('keydown',event=>{if(event.target===row&&['Enter',' '].includes(event.key)){event.preventDefault();send('profile',item.id);}});
    // Four-step speed stripe on the card edge, matching the Android client's tiers.
    if(item.speed){const stripe=el('span','speed-stripe');stripe.style.background=item.speed;stripe.setAttribute('aria-hidden','true');row.append(stripe);}
    const copy=el('div','profile-copy');
    copy.append(roll(item.name,'profile-name'),roll(item.host,'profile-host','ltr'),countryLine(item.country,roll('','profile-result'),item.name));
    const probes=el('div','probe-values');
    for(const kind of ['direct-ping','ping']){
      const badge=el('div','probe-badge '+kind);
      badge.append(el('span','probe-label'),el('bdi','probe-number'));
      probes.append(badge);
    }
    row.append(copy,probes);
    patchProfileProbe(row,item.probe,data.strings.TUNNEL_LATENCY_LABEL);
    const actions=el('div','actions');const edit=button(data.strings.EDIT,()=>send('edit',item.id),'edit');edit.disabled=!item.edit;const more=button(data.strings.MORE,()=>send('profile-menu',item.id),'more');const remove=button(data.strings.DELETE,()=>send('delete',item.id),'trash');remove.disabled=!item.delete;actions.append(edit,more);row.append(actions);return row;
  }
  function updateRoll(node,text,color) {
    if(!node)return false;
    const span=node.querySelector('.roll-track > span');
    const changed=span.textContent!==text;
    if(changed){span.textContent=text;node.setAttribute('aria-label',text);}
    if(color!==undefined)node.style.color=color;
    return changed;
  }
  function updateBadge(node,label,value,color,tooltip,shortLabel) {
    node.hidden=!value;
    node.title=tooltip;
    node.style.color=color;
    node.setAttribute('aria-label',label+' '+value);
    node.firstElementChild.textContent=shortLabel||label;
    node.lastElementChild.textContent=value;
  }
  function patchProfileProbe(row,probe,tunnelLabel) {
    const info=row.querySelector('.profile-result');
    const changed=updateRoll(info,probe.protocol+(probe.result?' · '+probe.result:''),probe.resultColor);
    updateBadge(row.querySelector('.direct-ping'),probe.directLabel,probe.directPing,probe.directColor,probe.directTooltip,probe.directKind);
    updateBadge(row.querySelector('.ping'),tunnelLabel,probe.ping,probe.pingColor,probe.pingTooltip,'HTTPS');
    return changed?info:null;
  }

  function patchProbeGroup(section,update,strings) {
    const head=section.querySelector('.collection-head');
    const test=head.querySelector('.test-button');
    const state=update.running?'stop':'ping';
    if(test.dataset.state!==state){
      const label=update.running?strings.STOP_TEST:strings.QUICK_PING;
      test.setAttribute('aria-label',label);
      test.title=label;
      test.dataset.state=state;
      test.replaceChildren(icon(update.running?'stop':'speed'));
    }
    test.setAttribute('aria-busy',String(update.running));
    test.disabled=update.stopping||(!update.running&&!update.testEnabled);
    let progress=head.querySelector('.collection-test-progress');
    if(update.running){
      if(!progress){progress=el('progress','collection-test-progress');head.append(progress);}
      progress.max=update.total;
      progress.value=update.progress;
    }else progress?.remove();

    let activity=head.querySelector('.collection-activity');
    if(!update.activity)return;
    head.querySelector('.collection-status')?.remove();
    head.querySelector('.summary')?.remove();
    if(!activity){
      activity=roll('','collection-activity');
      activity.setAttribute('role','status');
      activity.setAttribute('aria-live','polite');
      head.firstElementChild.after(activity);
    }
    activity.dataset.busy=String(update.activity.running);
    if(updateRoll(activity,update.activity.text,update.activity.color))dirtyProbeRolls.add(activity);
  }

  const dirtyProbeRolls=new Set();
  let probeFrame=0;
  function patchProbes(patch) {
    if(!model)return;
    const byId=new Map(patch.rows.map(row=>[row.id,row.probe]));
    for(const view of [model,deferredModel]){
      if(!view)continue;
      if(byId.size)for(const group of view.groups)for(const item of group.rows){
        const probe=byId.get(item.id);
        if(probe)item.probe=probe;
      }
      for(const update of patch.groups){
        const group=view.groups.find(entry=>entry.id===update.id);
        if(group)Object.assign(group,update);
      }
      if(patch.live){
        const {ping,detail,detailColor,up,down,total}=patch.live;
        Object.assign(view.hero,{ping,detail,detailColor});
        Object.assign(view.footer,{up,down,total});
      }
    }
    const nodes=byId.size>1?new Map([...app.querySelectorAll('[data-profile]')].map(row=>[row.dataset.profile,row])):null;
    for(const [id,probe] of byId){
      const row=nodes?nodes.get(id):app.querySelector('[data-profile="'+CSS.escape(id)+'"]');
      const dirty=row&&patchProfileProbe(row,probe,model.strings.TUNNEL_LATENCY_LABEL);
      if(dirty)dirtyProbeRolls.add(dirty);
    }
    for(const update of patch.groups){
      const group=app.querySelector('[data-group="'+CSS.escape(update.id)+'"]');
      if(group)patchProbeGroup(group,update,model.strings);
    }
    if(patch.live){
      const ping=app.querySelector('.hero-ping'), detail=app.querySelector('.hero-detail');
      if(ping)ping.textContent=patch.live.ping;
      if(updateRoll(detail,patch.live.detail,patch.live.detailColor))dirtyProbeRolls.add(detail);
      const traffic=app.querySelector('.footer-traffic');
      if(traffic){
        traffic.firstElementChild.textContent=patch.live.up+'  '+patch.live.down;
        traffic.lastElementChild.textContent=patch.live.total;
      }
    }
    if(dirtyProbeRolls.size&&!probeFrame)probeFrame=requestAnimationFrame(()=>{
      probeFrame=0;
      const visible=[...dirtyProbeRolls].filter(node=>node.isConnected);
      dirtyProbeRolls.clear();
      if(visible.length)measureRolls(visible);
    });
  }
  function collection(group,data) {
    const section=el('section','collection');section.dataset.group=group.id;if(group.selected)section.setAttribute('aria-current','true');const head=el('div','collection-head'+(group.selected?' selected':'')+(group.active?' active':''));
    const top=el('div','collection-top'),label=el('div','collection-label');const identity=el('div','collection-identity');identity.append(roll(group.name,'collection-name'),countryLine(group.country,roll(group.meta,'muted'),group.name));label.append(identity);
    // Touching the card makes it the visible choice and opens it; the chevron
    // button only expands, so opening another group keeps the current choice.
    label.addEventListener('click',()=>send('select-group',group.id));top.append(label);
    const actions=el('div','actions');
    const toggle=button(group.open?data.strings.HIDE_PATHS:data.strings.SHOW_PATHS,
      ()=>send('toggle',group.id),group.open?'up':'down');
    toggle.setAttribute('aria-expanded',String(group.open));
    // The card can outlive multiple model snapshots. Use the same state
    // patchProbeGroup uses for the icon and the accessible label.
    const test=button(group.running?data.strings.STOP_TEST:data.strings.QUICK_PING,
      event=>send(event.currentTarget.dataset.state==='stop'?'stop':'ping',group.id),
      group.running?'stop':'speed','test-button');
    test.dataset.test='quick-ping';
    test.dataset.state=group.running?'stop':'ping';
    test.disabled=group.stopping||(!group.running&&!group.testEnabled);
    test.setAttribute('aria-busy',String(group.running));
    const power=button(group.powerLabel||data.strings.CONNECT,
      ()=>send('group-power',group.id),'power','group-power'+(group.active?' connected':''));
    power.disabled=group.powerEnabled===false;
    const more=button(data.strings.MORE,()=>send('group-menu',group.id),'more');
    actions.append(test,toggle,power,more);
    top.append(actions);
    head.append(top);
    if(group.activity){const activity=roll(group.activity.text,'collection-activity');activity.setAttribute('role','status');activity.setAttribute('aria-live','polite');activity.dataset.busy=String(group.activity.running);activity.style.color=group.activity.color;head.append(activity);}else if(group.status)head.append(roll(group.status,'collection-status'));
    // Usage and remaining time belong on the card itself, not only after it is
    // opened; Android shows them on the collapsed collection too.
    if(group.quota){const quota=el('div','quota');quota.append(roll(group.quota.used),roll([group.quota.remaining,group.quota.time,group.quota.note,group.quota.percent].filter(Boolean).join(' · ')));head.append(quota);}
    for(const donor of group.donations||[]){
      const usage=el('div','donation-usage');
      const title=el('div','donation-title');
      const flag=countryImage(donor.country);
      if(flag)title.append(flag);
      title.append(el('span','', [localizedCountry(donor.country),donor.title].filter(Boolean).join(' · ')));
      usage.append(title,el('div','',donor.balance));
      if(Number.isFinite(donor.percent)){
        const bar=el('progress');bar.max=100;bar.value=donor.percent;
        bar.setAttribute('aria-label',donor.balance);usage.append(bar);
      }
      usage.append(el('div','donation-stamp',[donor.expiry,donor.at].filter(Boolean).join(' · ')));
      head.append(usage);
    }
    if(group.open&&group.summary&&!group.activity)head.append(roll(group.summary,'summary'));
    if(group.running){const progress=el('progress','collection-test-progress');progress.max=group.total;progress.value=group.progress;head.append(progress);}section.append(head);
    if(group.open){const profiles=el('div','profiles');group.rows.forEach(item=>profiles.append(profile(item,data)));section.append(profiles);}return section;
  }
  let seconds=60;
  function monitor(data) {
    const s=data.strings, stats=data.monitor, panel=el('aside','monitor');
    panel.setAttribute('aria-label',s.CONNECTION_DETAILS);
    const head=el('div','monitor-heading');
    head.append(el('h2','',s.CONNECTION_DETAILS));
    head.append(connectionPower(data,true));panel.append(head);
    const metrics=el('div','metrics');
    function metric(label,value,cls=''){
      const box=el('div','metric '+cls), v=el('b','',value||'—');
      v.dir='ltr';box.append(el('span','',label),v);return box;
    }
    metrics.append(metric(s.DOWNLOAD_RATE,stats?data.footer.down:'','receive'),
                   metric(s.UPLOAD_RATE,stats?data.footer.up:'','send'));
    const plot=el('section','plot'),bar=el('div','plot-bar'),graph=el('div','graph');
    const switches=el('div','windows');
    bar.append(el('strong','',s.SESSION_TRAFFIC),switches);
    function draw(){
      const rows=stats?.samples||[], end=rows.at(-1)?.[0];
      const points=rows.filter(p=>p[0]>=end-seconds);
      graph.replaceChildren();
      for(const b of switches.children)b.setAttribute('aria-pressed',String(+b.value===seconds));
      if(points.length<2){
        graph.append(el('span','muted',stats?s.STATS_UNAVAILABLE:data.hero.title));return;
      }
      const top=Math.max(1,...points.flatMap(p=>p.slice(1)));
      const chart=document.createElementNS(NS,'svg');
      chart.setAttribute('viewBox','0 0 400 150');chart.setAttribute('preserveAspectRatio','none');
      chart.setAttribute('aria-hidden','true');
      for(const col of [1,2]){
        const curve=document.createElementNS(NS,'path');
        curve.setAttribute('class',col===1?'receive':'send');
        curve.setAttribute('d',points.map(([t,d,u],i)=>{
          const x=400*(1+(t-end)/seconds),y=144-138*(col===1?d:u)/top;
          return (i&&t-points[i-1][0]<=5?'L':'M')+x+' '+y;
        }).join(' '));
        chart.append(curve);
      }
      graph.append(chart,el('small','peak',top>=1048576?(top/1048576).toFixed(2)+' MiB/s':top>=1024?(top/1024).toFixed(1)+' KiB/s':Math.round(top)+' B/s'));
    }
    for(const [n,label] of [[60,'60 s'],[300,'5 min']]){
      const b=button(label,()=>{seconds=n;draw();});b.textContent=label;b.value=n;switches.append(b);
    }
    draw();plot.append(bar,graph);
    const totals=el('div','metrics');
    totals.append(metric('↓ '+s.SESSION_TRAFFIC,stats?.received),metric('↑ '+s.SESSION_TRAFFIC,stats?.sent));
    const info=el('section','path-info');
    for(const [label,value] of [[s.ACTIVE_PATH,stats?.path||'—'],[s.LAST_TEST,stats?.latency||'—']]){
      const line=el('div',''),v=el('bdi','',value);line.append(el('span','',label),v);info.append(line);
    }
    panel.append(metrics,plot,totals,info,el('small','muted',s.TRAFFIC_SCOPE));
    return panel;
  }
  function connectionPower(data,wide=false) {
    const s=data.strings,state=data.hero.state,connected=state==='connected',working=['connecting','disconnecting'].includes(state);
    const action=connected?s.DISCONNECT:state==='connecting'?s.CANCEL:state==='disconnecting'?(s.DISCONNECTING||s.DISCONNECT):s.CONNECT;
    const control=button(action,()=>send('power'),'power','power'+(wide?' monitor-power':'')+(connected?' connected':'')+(working?' working':''));
    if(wide)control.append(el('span','power-label',action));
    control.dataset.power=wide?'wide':'compact';control.disabled=!data.hero.enabled||state==='disconnecting';control.setAttribute('aria-busy',String(working));
    return control;
  }
  function footer(data) {
    const isHome=!data.depth,connected=data.hero.state==='connected';
    const result=el('footer','footer'+(isHome?' hero connection-dock ':' page-status')+(connected?' connected':''));
    if(isHome){
      const labels=el('div','dock-labels'),line=el('div','dock-title');line.append(icon('shield'));
      const title=roll(data.hero.title,'hero-title footer-status');title.style.color=data.hero.color;line.append(title);labels.append(line);
      if(data.hero.name)labels.append(roll(data.hero.name,'hero-name'));
      const detail=roll(data.hero.detail,'hero-detail');detail.style.color=data.hero.detailColor;labels.append(detail);
      result.append(labels);
      // Review 26: the two actions sit stacked beside the status card (add on
      // top, connect below), like the approved macOS design's dock. The card
      // itself stays compact and the actions never overlap its text.
      const dock=el('div','dock-actions'),frame=el('div','power-frame');
      const add=button(data.strings.ADD,()=>send('add'),'plus','add');add.disabled=data.busy;dock.append(add);
      frame.append(connectionPower(data));dock.append(frame);result.append(dock);
    }else{
      const title=roll(data.footer.title,'footer-status');title.style.color=data.footer.color;result.append(title,roll(data.footer.detail,'muted'));
    }
    const traffic=el('div','footer-traffic');traffic.append(el('span','',data.footer.up+'  '+data.footer.down),el('span','',data.footer.total));result.append(traffic);
    const version=el('small','muted app-version','v'+data.footer.version);version.dir='ltr';result.append(version);
    if(data.footer.notice){const note=roll(data.footer.notice,'footer-note');note.style.color=data.footer.noticeColor;result.append(note);}
    if(data.footer.error){const note=roll(data.footer.error,'footer-note');note.style.color='var(--bad)';result.append(note);}
    return result;
  }
  function popup(items,data) {
    const shade=el('div','menu-shade');shade.addEventListener('click',()=>send('close-menu'));const menu=el('div','menu');menu.setAttribute('role','menu');menu.addEventListener('click',event=>event.stopPropagation());
    function append(entries,parent){entries.forEach(item=>{if(item.kind==='separator'){parent.append(el('hr'));return;}if(item.kind!=='item')return;if(item.children.length){const details=el('details');details.append(el('summary','',item.label));const child=el('div');append(item.children,child);details.append(child);parent.append(details);}else{const action=button(item.label,()=>send('native',item.id));action.textContent=(item.selected?'✓  ':'')+item.label;
      const flag=countryImage(item.country);
      if(flag){
        const name=localizedCountry(item.country);
        if(name){
          const label=name+item.label.slice(item.label.split(' · ')[0].length);
          action.textContent=(item.selected?'✓  ':'')+label;
          action.setAttribute('aria-label',label);
        }
        action.prepend(flag);
      }
      action.disabled=!item.enabled;action.setAttribute('role','menuitem');parent.append(action);}});}
    append(items,menu);shade.append(menu);return shade;
  }
  // The menu is its own layer. Opening or closing it used to rebuild the whole
  // shell, cards included, which is what made the drawer stutter on Windows.
  function syncPopup(data) {
    const next = data.popup ? JSON.stringify(data.popup) : '';
    if (next === popupSignature) return;
    popupSignature = next;
    if(!popupNode&&data.popup)popupReturn=document.activeElement;
    if(popupNode){popupNode.remove();popupNode=null;}
    app.inert=!!data.popup;
    if(data.popup){
      popupNode=popup(data.popup,data);document.body.append(popupNode);
      const menu=popupNode.querySelector('.menu');menu.tabIndex=-1;
      const available=()=>Array.from(menu.querySelectorAll('button:not(:disabled),summary')).filter(n=>n.getClientRects().length);
      (available()[0]||menu).focus({preventScroll:true});
      menu.addEventListener('keydown',e=>{
        if(!['ArrowDown','ArrowUp','Home','End','Tab'].includes(e.key))return;
        const items=available();e.preventDefault();if(!items.length)return;
        const step=e.key==='ArrowUp'||(e.key==='Tab'&&e.shiftKey)?-1:1;
        const i=items.indexOf(document.activeElement);
        items[e.key==='Home'?0:e.key==='End'?items.length-1:(i+step+items.length)%items.length].focus();
      });
    }else{
      if(popupReturn?.isConnected)popupReturn.focus({preventScroll:true});
      popupReturn=null;
    }
  }
  function sameKeys(left,right,skip){
    if(!left||!right||typeof left!=='object'||typeof right!=='object')return false;
    const a=Object.keys(left).filter(key=>!skip.includes(key));
    if(a.length!==Object.keys(right).filter(key=>!skip.includes(key)).length)return false;
    for(const key of a)if(JSON.stringify(left[key])!==JSON.stringify(right[key]))return false;
    return true;
  }
  // Tapping a collection changes only which group is open and which one is the
  // choice. Rebuilding the whole shell for that made a large group feel like a
  // freeze, so apply exactly those two changes to the live DOM.
  function patchGroups(data,started){
    if(!model||data.depth!==0||model.depth!==0)return false;
    const {groups:next,popup,compact,focused,header:headerModel,navigation,...rest}=data;
    const {groups:previous,popup:oldPopup,compact:oldCompact,focused:oldFocused,header:oldHeader,navigation:oldNav,...oldRest}=model;
    if(JSON.stringify(rest)!==JSON.stringify(oldRest))return false;
    if(!!compact!==!!oldCompact||JSON.stringify(headerModel)!==JSON.stringify(oldHeader)||JSON.stringify(navigation)!==JSON.stringify(oldNav))return false;
    if(next.length!==previous.length)return false;
    for(let i=0;i<next.length;i++){
      if(next[i].id!==previous[i].id)return false;
      if(next[i].open!==previous[i].open){if(!sameKeys(next[i],previous[i],['open','selected','active','rows','status','summary']))return false;}
      else if(!sameKeys(next[i],previous[i],['selected','active']))return false;
    }
    const sections=[...app.querySelectorAll('.home-scroll .collection')];
    if(sections.length!==next.length)return false;
    for(let i=0;i<next.length;i++)if(sections[i].dataset.group!==next[i].id)return false;
    for(let i=0;i<next.length;i++){
      const group=next[i],section=sections[i],head=section.querySelector('.collection-head');
      if(!head)return false;
      if(group.open!==previous[i].open){
        const existing=section.querySelector('.profiles');
        if(group.open){
          const profiles=el('div','profiles');group.rows.forEach(item=>profiles.append(profile(item,data)));section.append(profiles);
        }else if(existing)existing.remove();
        const toggle=head.querySelector('.actions button[aria-expanded]');
        if(toggle){toggle.setAttribute('aria-expanded',String(group.open));toggle.replaceChildren(icon(group.open?'up':'down'));}
      }
      head.classList.toggle('selected',!!group.selected);head.classList.toggle('active',!!group.active);
      if(group.selected)section.setAttribute('aria-current','true');else section.removeAttribute('aria-current');
      const profiles=section.querySelector('.profiles');
      if(profiles)for(const row of profiles.children){
        const item=group.rows.find(entry=>entry.id===row.dataset.profile);
        if(!item)continue;
        row.classList.toggle('selected',!!item.selected);row.classList.toggle('active',!!item.active);
        row.setAttribute('aria-pressed',String(!!item.selected));
      }
    }
    model=data;hostFocused=!!focused;activity();
    const {popup:ignoredBodyPopup,compact:ignoredCompact,focused:ignoredFocus,header:ignoredHeader,navigation:ignoredNavigation,...body}=data;
    lastBase=JSON.stringify(body);lastHeader=JSON.stringify(headerModel);lastNavigation=JSON.stringify(navigation);
    syncPopup(data);scheduleMeasure();
    window.__perf41=Object.assign(window.__perf41||{}, {buildMs:Math.round(performance.now()-started),rows:document.querySelectorAll('.profile').length,patched:true});
    return true;
  }
  function render(data) {
    const renderStart=performance.now();
    const oldMonitor=app.querySelector('.monitor');
    const previousOffset=oldMonitor?.scrollTop||0;
    // Polls change the chart and counters independently of the card list.
    // Keep focused controls, pending search input and scroll positions intact.
    if(oldMonitor && model && !data.depth && !model.depth &&
       sameKeys(data,model,['monitor','footer']) &&
       (JSON.stringify(data.monitor)!==JSON.stringify(model.monitor) ||
        JSON.stringify(data.footer)!==JSON.stringify(model.footer))){
      const focusedWindow=oldMonitor.contains(document.activeElement)?document.activeElement.value:null, focusedPower=document.activeElement?.dataset?.power;
      const panel=monitor(data);
      oldMonitor.replaceWith(panel);panel.scrollTop=previousOffset;
      if(focusedWindow)panel.querySelector('.windows button[aria-pressed="true"]')?.focus({preventScroll:true});
      app.querySelector('.footer').replaceWith(footer(data));
      if(focusedPower)app.querySelector('[data-power='+CSS.escape(focusedPower)+']')?.focus({preventScroll:true});
      model=data;
      const {popup,compact,focused,header,navigation,...body}=data;
      lastBase=JSON.stringify(body);scheduleMeasure();return;
    }
    if(patchGroups(data,renderStart))return;
    // Width, host focus and popup updates do not change home/page content.
    // Preserve the live cards, scroll nodes, inputs and animation clocks.
    const {popup:ignoredPopup,compact,focused,header:headerModel,navigation,...body}=data;
    const base=JSON.stringify(body),headerKey=JSON.stringify(headerModel),navKey=JSON.stringify(navigation);
    model=data;hostFocused=!!focused;motion=!!data.motion;activity();
    if(base===lastBase){
      const focus=document.activeElement,nativeId=focus?.dataset?.native;
      app.querySelector('.workspace')?.classList.toggle('compact',!!compact);
      if(headerKey!==lastHeader)app.querySelector('.topbar')?.replaceWith(header(data));

      lastHeader=headerKey;lastNavigation=navKey;syncPopup(data);
      if(nativeId&&!focus.isConnected&&hostFocused)app.querySelector('[data-native="'+CSS.escape(nativeId)+'"]')?.focus({preventScroll:true});
      scheduleMeasure();
      window.__perf41=Object.assign(window.__perf41||{}, {buildMs:0,rows:document.querySelectorAll('.profile').length});
      return;
    }
    lastBase=base;lastHeader=headerKey;lastNavigation=navKey;
    const animations=new Map();
    const rollKey=node=>(node.closest('[data-profile]')?.dataset.profile||node.closest('[data-group]')?.dataset.group||node.closest('.hero')&&'hero'||node.closest('.footer')&&'footer'||'page')+':'+node.textContent;
    app.querySelectorAll('.roll').forEach(node=>{const animation=node.firstElementChild?.getAnimations()[0];if(animation)animations.set(rollKey(node),animation.currentTime);});
    model=data;hostFocused=!!data.focused;motion=!!data.motion;document.documentElement.lang=data.language;document.documentElement.dir=data.rtl?'rtl':'ltr';document.body.dataset.theme=data.theme;accent(data);activity();
    const focus=document.activeElement,field=focus?.dataset?.field,nativeId=focus?.dataset?.native,profileId=focus?.dataset?.profile,start=focus?.selectionStart,end=focus?.selectionEnd,pendingValue=field&&fieldTimers.has(field)?focus.value:null;
    const samePage=currentPage===data.pageKey;
    remember(currentPage,app.querySelector('.home-scroll,.page-scroll'),focus);
    const saved=restore(data.pageKey,data.depth),scanOffsets=saved?.scans||new Map();
    const textScroll=field&&samePage?focus.scrollTop:0;

    const indexQuery=samePage?app.querySelector('.index-query'):null;
    const indexTop=app.querySelector('.index-list')?.scrollTop||0;
    const layers=samePage?app.querySelectorAll('[data-chain-layer]').length:0;
    const shell=el('div','shell'+(data.depth?' subpage':' home-layout'));shell.append(header(data));const work=el('div','workspace'+(data.compact?' compact':''));const content=el('main','content');
    if(data.depth){content.append(pageSection(data,indexQuery?.value||''));}else{
      if(data.searchOpen){const query=el('input','query');query.value=data.query;query.placeholder=data.strings.SEARCH;query.dataset.field='query';query.addEventListener('input',()=>send('query','',query.value));query.addEventListener('keydown',event=>{if(event.key==='Enter')send('search');});content.append(query);}
      const home=el('div','home-scroll');
      if(!data.searchOpen){const free=button(data.strings.ROVUNET_FREE_GET,()=>send('free-sources'),'shield','free-entry');free.append(el('span','',data.strings.ROVUNET_FREE_GET),icon('down'));free.disabled=data.busy;home.append(free);}
      data.groups.forEach(group=>home.append(collection(group,data)));if(!data.groups.length){const empty=el('div','empty');empty.append(el('h2','',data.emptyTitle),el('small','',data.emptyHint));home.append(empty);}content.append(home);
    }
    content.append(footer(data));
    if(data.depth)work.append(content);
    else {
      const split=el('div','home-split');
      split.append(content,monitor(data));work.append(split);
    }
    shell.append(work);app.replaceChildren(shell);syncPopup(data);
    const panel=app.querySelector('.monitor');
    if(panel)panel.scrollTop=previousOffset;
    const nextHome=app.querySelector('.home-scroll');if(nextHome){nextHome.scrollTop=saved?.top||0;}const nextPage=app.querySelector('.page-scroll');if(nextPage)nextPage.scrollTop=saved?.top||0;

    currentPage=data.pageKey;
    // A card click changes the model, which rebuilds the list; without this the
    // replaced card would drop keyboard focus and the old card would keep it.
    for(const list of app.querySelectorAll('[data-scan-page]'))list.scrollTop=scanOffsets.get(list.dataset.scanPage)||0;
    const scanKey=focus?.dataset?.scanKey;
    let replacement=focus?.dataset?.power?app.querySelector('[data-power='+CSS.escape(focus.dataset.power)+']'):focus?.classList?.contains('free-entry')?app.querySelector('.free-entry'):scanKey&&scanOffsets.size?app.querySelector('[data-scan-key="'+CSS.escape(scanKey)+'"]'):field?app.querySelector('[data-field="'+CSS.escape(field)+'"]'):nativeId?app.querySelector('[data-native="'+CSS.escape(nativeId)+'"]'):profileId?app.querySelector('[data-profile="'+CSS.escape(profileId)+'"]'):null;
    if(samePage&&focus?.classList?.contains('test-button')){
      const groupId=focus.closest('[data-group]')?.dataset.group;
      if(groupId)replacement=app.querySelector('[data-group="'+CSS.escape(groupId)+'"] .test-button:not(:disabled)');
    }
    if(focus?.dataset?.tabGroup&&samePage)replacement=app.querySelector('[data-tab-group="'+CSS.escape(focus.dataset.tabGroup)+'"][aria-selected="true"]');
    if(!samePage){
      replacement=saved?.action?app.querySelector('[data-native="'+CSS.escape(saved.action)+'"]'):null;
      if(!replacement&&saved?.profile)replacement=app.querySelector('[data-profile="'+CSS.escape(saved.profile)+'"]');
      if(!replacement&&nextPage)replacement=nextPage.querySelector('.n-toolbar button');
    }
    if(replacement&&hostFocused&&samePage&&(field||nativeId)){if(pendingValue!==null)replacement.value=pendingValue;replacement.focus({preventScroll:true});if(Number.isInteger(start)&&replacement.setSelectionRange)try{replacement.setSelectionRange(start,end);}catch{}if(field)replacement.scrollTop=textScroll;}
    else if(replacement&&hostFocused)replacement.focus({preventScroll:true});
    const nextQuery=app.querySelector('.index-query');
    if(nextQuery&&indexQuery){
      app.querySelector('.index-list').scrollTop=indexTop;
      if(focus===indexQuery&&hostFocused&&nextQuery.getClientRects().length){
        nextQuery.focus({preventScroll:true});if(Number.isInteger(start))nextQuery.setSelectionRange(start,end);
      }
    }
    if(layers&&hostFocused&&!data.popup){
      const nextLayers=app.querySelectorAll('[data-chain-layer]');
      if(nextLayers.length>layers){
        const added=nextLayers[nextLayers.length-1];added.focus({preventScroll:true});added.scrollIntoView({block:'center'});
      }
    }
    // Restore clocks before the next paint, including the frame that deactivates the window.
    measureRolls();app.querySelectorAll('.roll').forEach(node=>{const time=animations.get(rollKey(node)),animation=node.firstElementChild?.getAnimations()[0];if(animation&&Number.isFinite(time))animation.currentTime=time;});
    window.__perf41=Object.assign(window.__perf41||{}, {buildMs:Math.round(performance.now()-renderStart),rows:document.querySelectorAll('.profile').length});
  }
  document.addEventListener('keydown',event=>{
    if(event.key!=='Escape'||event.defaultPrevented||event.isComposing)return;
    if(model?.popup){event.preventDefault();send('close-menu');}
    else if(model?.depth&&event.target?.tagName!=='SELECT'){
      const back=app.querySelector('.n-toolbar button');
      if(back&&!back.disabled){event.preventDefault();back.click();}
    }
  });
  window.chrome?.webview?.addEventListener('message',event=>{if(event.data?.version===1){if(event.data.kind==='probe'){patchProbes(event.data);return;}if(pressedPointers.size)deferredModel=event.data;else{deferredModel=null;render(event.data);}}});
  send('ready');
})();
