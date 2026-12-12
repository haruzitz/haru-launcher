(()=>{
 const panel=document.getElementById('essentials');
 const t=(en,pt)=>document.documentElement.lang.startsWith('pt')?pt:en;
 const names={keys:'TrueKeys',hook:'ScriptHook VI',native:'Native Settings',icons:'Controller Icons'};
 const post=(path,body)=>api(path,{method:'POST',body});
 let last='',busy=false,loading=false;
 const badge=document.createElement('button');
 badge.className='primary-btn small';badge.hidden=true;
 document.querySelector('.topbar-actions').prepend(badge);
 badge.onclick=()=>{document.querySelector('[data-view=home]').click();panel.scrollIntoView({block:'center'})};
 async function act(action,body={},path='/api/essentials'){
   if(busy)return;
   busy=true;panel.inert=true;
   panel.querySelector('output').textContent=t('Working…','Processando…');
   try{
     const result=await post(path,{action,...body});
     if(!result.ok)throw Error(result.error||'Error');
     if(action==='build')pollUpdates();
     if(action==='mod')toast(t('See Downloads for progress.','Acompanhe em Downloads.'),'ok');
     if(action==='apply')toast(t('Installation verified.','Instalação verificada.'),'ok');
   }catch(e){toast(e.message,'err')}
   finally{busy=false;panel.inert=false;last='';load()}
 }
 async function load(){
   if(loading||busy||document.hidden)return;
   loading=true;
   try{
     const build=currentPlayableBuild()||'';
     const [d,u]=await Promise.all([api('/api/essentials?build='+encodeURIComponent(build)),api('/api/updates')]);
     if(busy||build!==(currentPlayableBuild()||''))return;
     if(JSON.stringify(state.updates)!==JSON.stringify(u.updates||[])){
       state.updates=u.updates||[];renderUpdates();
     }
     if((u.updates||[]).some(x=>x.state==='error'))d.failed++;
     const builds=(u.updates||[]).filter(x=>x.updateAvailable&&!['downloading','installing'].includes(x.updateState));
     const sig=JSON.stringify([build,d,builds,document.documentElement.lang]);
     if(sig===last)return;
     state.offlineBuild=d.items.some(x=>x.id==='native'&&x.version)?build:null;
     if(state.offlineBuild)document.getElementById('btnPlayOnline').hidden=true;
     const count=builds.length+d.mods.length+d.items.filter(x=>x.update).length+Number(!!d.app);
     badge.hidden=!count;badge.textContent=t('Updates','Atualizações')+' · '+count;
     const needs=d.items.some(x=>x.supported&&!x.version);
     const newer=d.items.some(x=>x.update);
     const update=t('Update','Atualizar');
     const picked=panel.querySelector('select')?.value;
     const style=panel.dataset.build===build&&picked?picked:d.style||'Keyboard';
     panel.dataset.build=build;
     const actions=[];
     const line=(name,v,fn)=>{actions.push(fn);return `<div class="essLine"><strong>${esc(name)} · ${esc(v)}</strong><button class="primary-btn small" data-do="${actions.length-1}">${update}</button></div>`};
     let alerts=d.app?line('Haru Launcher',d.app,()=>act('app')):'';
     for(const x of builds){
       const assets=x.assets||[],zip=assets.find(a=>/\.zip$/i.test(a.name))||assets[0];
       if(zip)alerts+=`<div class="essLine"><strong>${esc(x.name||x.id)}</strong>${buildUpdateButton(x)}</div>`;
       else alerts+=`<p>${esc(x.name||x.id)} · ${esc(x.latest)} · ${t('No installer available','Sem instalador disponível')}</p>`;
     }
     for(const x of d.mods)alerts+=line(x.name,x.version,()=>act('mod',{id:x.id,targetBuild:x.targetBuild},'/api/mods/install'));
     panel.innerHTML=`<div class="essLine"><h2 class="panel-title">${t('Default mods','Mods padrão')} · ${esc(build||'GTA VI')}</h2><button class="ghost-btn small" id="essCheck" ${d.checking?'disabled':''}>${d.checking?t('Checking…','Verificando…'):t('Check for updates','Buscar atualizações')}</button></div>
     <div class="essItems">${d.items.map(x=>`<div><strong>${names[x.id]}</strong><small class="${x.update?'essNew':''}">${!x.supported?t('Requires LARP','Requer LARP'):x.update?esc(x.version)+' → '+esc(x.latest):x.version?'✓ '+esc(x.version):t('Pending','Pendente')+' · '+esc(x.latest)}</small></div>`).join('')}</div>
     <div class="essLine"><label><input type="checkbox" ${d.auto?'checked':''}> ${t('Install missing mods on Play · Story mode only','Instalar mods ausentes ao jogar · Só modo história')}</label>
     <label>${t('Icons','Ícones')} <select class="select" ${build?'':'disabled'}>${['Keyboard','Xbox','PlayStation'].map(s=>`<option value="${s}" ${s===style?'selected':''}>${s==='Keyboard'?t('Keyboard','Teclado'):s}</option>`).join('')}</select></label>
     <button class="${needs||newer?'primary':'outline'}-btn small" id="essApply">${newer?update:needs?t('Install now','Instalar agora'):t('Apply icons','Aplicar ícones')}</button></div>
     <output role="status" class="muted">${d.failed?t('Some update checks failed.','Algumas consultas falharam.'):t('TrueKeys uses the shared game folder. Native Settings requires offline play.','TrueKeys usa a pasta compartilhada do jogo. Native Settings exige modo offline.')}</output>${alerts}`;
     panel.querySelector('#essApply').onclick=()=>act('apply',{build,style:panel.querySelector('select').value});
     panel.querySelector('#essCheck').onclick=()=>act('check');
     panel.querySelector('input').onchange=e=>act('auto',{enabled:e.target.checked});
     panel.querySelectorAll('[data-do]').forEach(b=>b.onclick=actions[b.dataset.do]);
     last=sig;
   }catch(e){if(!last)panel.textContent=t('Could not check updates.','Não foi possível verificar as atualizações.')}
   finally{loading=false}
 }
 window.addEventListener('haru-ready',load);
 window.addEventListener('focus',load);
 document.querySelector('#view-home').addEventListener('click',()=>setTimeout(load,200));
 setInterval(load,8000);setTimeout(load,600);
})();
(()=>{
 const panel=document.querySelector('#nativeSettings'),box=panel.querySelector('div');
 const t=(en,pt)=>document.documentElement.lang.startsWith('pt')?pt:en;
 let busy=false,signature='';
 async function sync(){
   if(!panel.open||!panel.offsetWidth||busy||document.hidden)return;
   busy=true;
   try{
     const build=currentPlayableBuild()||'';
     const data=await api('/api/native-settings?build='+encodeURIComponent(build));
     if(data.error)throw Error(data.error);
     const rows=data.rows||[];
     const id=build+document.documentElement.lang+JSON.stringify(rows.map(r=>r.hash));
     if(id===signature)return;
     if(!rows.length){box.textContent=t('Install Native Settings and run a compatible build first.','Instale o Native Settings e inicie uma build compatível primeiro.');signature=id;return}
     const selected=box.querySelector('select')?.value;
     box.innerHTML='<p>'+esc(build)+' · '+t('Same files as the game. Close it to edit. Restart to apply.','Mesmos arquivos do jogo. Feche o jogo para editar. Reinicie para aplicar.')+'</p><select class="select"></select><div></div>';
     const nav=box.querySelector('select'),list=box.querySelector('div');
     for(const name of new Set(rows.map(r=>r.section)))nav.add(new Option(name,name));
     if([...nav.options].some(o=>o.value===selected))nav.value=selected;
     function render(){
       list.replaceChildren();
       for(const row of rows.filter(r=>r.section===nav.value)){
         const label=document.createElement('label');label.className='spec-row';label.textContent=row.label;
         const field=document.createElement('select');field.className='select';
         for(const [value,text] of Object.entries(row.options))field.add(new Option(text||value,value));
         if(!Object.hasOwn(row.options,row.value))field.add(new Option(row.value,row.value));
         field.value=row.value;
         field.onchange=async()=>{
           if(busy){field.value=row.value;return}
           busy=true;box.inert=true;
           try{
             const {file,key,hash}=row;
             const r=await api('/api/native-settings',{method:'POST',body:{build,file,key,hash,value:field.value}});
             if(!r.ok)throw Error(r.error||'Native Settings');
           }catch(e){toast(e.message,'warn')}
           finally{busy=false;signature='';box.inert=false;sync()}
         };
         label.append(field);list.append(label);
       }
     }
     nav.onchange=render;render();signature=id;
   }catch(e){box.textContent=e.message;signature=''}
   finally{busy=false}
 }
 panel.ontoggle=sync;setInterval(sync,2500);
})();
