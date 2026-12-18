/* LUMA v3: original Antigravity interface with the working Smitch TCP command path. */
class LumaApp {
  constructor() {
    this.bulbIp = localStorage.getItem('luma_v3_bulb_ip') || '192.168.4.1';
    this.mockMode = localStorage.getItem('luma_v3_mock_mode') === 'true';
    this.state = { power:'UNKNOWN', dimmer:80, mode:'rgb', rgb:{hue:220,sat:100,hex:'#000080'}, white:{kelvin:4000,mireds:250,label:'Neutral White'}, connected:false };
    this.busy = false;
    this.initDOM(); this.initControllers(); this.bindEvents();
    if(this.mockMode) this.setConnectionStatus('mock','Mock Active','Simulated'); else this.testConnection(false);
  }
  initDOM() {
    const ids=['ambientGlow','statusPill','statusDot','statusLabel','ipBadge','tabRgb','tabWhite','rgbView','whiteView','colorSwatch','hexCode','colorDetails','kelvinValue','kelvinLabel','miredValue','brightnessSlider','brightnessPercent','powerBtn','powerBtnText','settingsModal','openSettingsBtn','closeSettingsBtn','bulbIpInput','testConnBtn','saveSettingsBtn','scanNetworkBtn','scanResultsList','mockModeToggle','testResultBox','diagStatus','diagMessage','v3CommandStatus','v3CommandLog'];
    ids.forEach(id=>this[id]=document.getElementById(id));
    this.bulbIpInput.value=this.bulbIp;this.ipBadge.textContent=this.bulbIp;this.mockModeToggle.checked=this.mockMode;
    fetch('/api/network-info').then(r=>r.json()).then(x=>{const el=document.getElementById('detectedSubnet');if(el)el.textContent=`${x.suggested_subnet}.0/24`}).catch(()=>{});
  }
  initControllers() {
    this.colorWheel=new LumaColorWheel('colorWheelCanvas','wheelPointer',c=>{this.state.rgb={hue:c.hue,sat:c.sat,hex:c.hex};this.updateRgbPreview(c);this.updateAmbientGlow(c.hex);if(c.isFinal)this.sendColor(c.hex)}, {notifyOnInit:false});
    this.whiteDial=new LumaWhiteDial('whiteDialCanvas','dialKnob',t=>{this.state.white={kelvin:t.kelvin,mireds:t.mireds,label:t.label};this.updateWhitePreview(t);this.updateAmbientGlow(t.color);if(t.isFinal)this.sendWhite(t.kelvin)}, {notifyOnInit:false});
    this.presetManager=new LumaPresetManager('presetSwatches',p=>this.applyPreset(p));
  }
  bindEvents() {
    this.tabRgb.onclick=()=>this.switchMode('rgb');this.tabWhite.onclick=()=>this.switchMode('white');
    document.querySelectorAll('.cct-btn').forEach(b=>b.onclick=()=>{document.querySelectorAll('.cct-btn').forEach(x=>x.classList.toggle('active',x===b));this.switchMode('white',false);this.whiteDial.setKelvin(Number(b.dataset.kelvin),true)});
    this.brightnessSlider.oninput=e=>{const n=Number(e.target.value);this.state.dimmer=n;this.brightnessPercent.textContent=`${n}%`};
    this.brightnessSlider.onchange=e=>this.send('/api/brightness',{value:Number(e.target.value)});
    document.querySelectorAll('.level-chip').forEach(b=>b.onclick=()=>{const n=Number(b.dataset.val);this.brightnessSlider.value=n;this.state.dimmer=n;this.brightnessPercent.textContent=`${n}%`;this.send('/api/brightness',{value:n})});
    this.powerBtn.onclick=()=>this.togglePower();document.getElementById('savePresetBtn').onclick=()=>this.saveCurrentPreset();
    document.querySelectorAll('[data-v3-color]').forEach(b=>b.onclick=()=>{this.switchMode('rgb',false);const hex=b.dataset.v3Color;const rgb=hex.match(/[A-Fa-f0-9]{2}/g).map(x=>parseInt(x,16));const hsv=this.rgbToHsv(...rgb);this.colorWheel.setColor(hsv.h,hsv.s,true)});
    this.openSettingsBtn.onclick=()=>this.openSettings();this.statusPill.onclick=()=>this.openSettings();this.closeSettingsBtn.onclick=()=>this.closeSettings();this.settingsModal.onclick=e=>{if(e.target===this.settingsModal)this.closeSettings()};
    this.testConnBtn.onclick=()=>{this.bulbIp=this.bulbIpInput.value.trim();this.testConnection(true)};this.scanNetworkBtn.onclick=()=>this.scanLocalNetwork();
    this.mockModeToggle.onchange=e=>{this.mockMode=e.target.checked;localStorage.setItem('luma_v3_mock_mode',String(this.mockMode));this.mockMode?this.setConnectionStatus('mock','Mock Active','Simulated'):this.testConnection(false)};
    this.saveSettingsBtn.onclick=()=>{this.bulbIp=this.bulbIpInput.value.trim();localStorage.setItem('luma_v3_bulb_ip',this.bulbIp);this.ipBadge.textContent=this.bulbIp;this.closeSettings();this.testConnection(false)};
    document.getElementById('v3Restart').onclick=()=>this.recovery('restart');document.getElementById('v3Followup').onclick=()=>this.recovery('firmware-followup');
  }
  async send(endpoint,payload={}) {
    if(this.busy){this.log('Busy','Previous command is still in progress. Wait for its result.');return {success:false,queued:true}}
    this.busy=true;this.v3CommandStatus.textContent='Sending…';this.v3CommandLog.textContent=`${endpoint} ${JSON.stringify(payload)}`;
    try { const r=await fetch(endpoint,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({...payload,ip:this.bulbIp,mock:this.mockMode})});const d=await r.json();this.log(d.success?'Command sent':'Command failed',d);if(d.success&&!this.mockMode)this.setConnectionStatus('online',d.acknowledged?'Reply received':'Sent · no reply',this.bulbIp);return d }
    catch(e){this.log('Request error',e.message);this.setConnectionStatus('offline','Error',this.bulbIp);return {success:false,error:e.message}}
    finally{this.busy=false}
  }
  log(title,data){this.v3CommandStatus.textContent=title;this.v3CommandLog.textContent=typeof data==='string'?data:JSON.stringify(data,null,2)}
  async recovery(kind){
    if(kind==='firmware-followup'){
      // Same kind spelling as SmitchLocalCopy v2.
      if(!confirm('Send the APK firmware follow-up 0000xx03? Use only for bulb firmware 1.2.0, 1.3.0, or 1.4.0.'))return;
      return this.send('/api/recovery',{kind:'firmware-followup'});
    }
    const label='model restart command (0000xx05SMTH)';if(!confirm(`Send ${label} once to 192.168.4.1:80?`))return;return this.send('/api/recovery',{kind});
  }
  sendColor(hex){this.state.mode='rgb';this.send('/api/color',{hex,bri:this.state.dimmer})}
  sendWhite(kelvin){this.state.mode='white';this.send('/api/white',{kelvin,dimmer:this.state.dimmer})}
  switchMode(mode,send=true){if(this.state.mode===mode){const already=this.state.mode==='rgb'?this.tabRgb.classList.contains('active'):this.tabWhite.classList.contains('active');if(already)return}this.state.mode=mode;const rgb=mode==='rgb';this.tabRgb.classList.toggle('active',rgb);this.tabWhite.classList.toggle('active',!rgb);this.rgbView.classList.toggle('active',rgb);this.whiteView.classList.toggle('active',!rgb);if(send){if(rgb)this.sendColor(this.state.rgb.hex);else this.sendWhite(this.state.white.kelvin)}}
  applyPreset(p){if(p.type==='rgb'){this.switchMode('rgb',false);this.colorWheel.setColor(p.hue,p.sat,true)}else{this.switchMode('white',false);this.whiteDial.setKelvin(p.kelvin,true)}}
  saveCurrentPreset(){if(this.state.mode==='rgb'){const x=this.state.rgb;this.presetManager.addCustomPreset({type:'rgb',name:`Custom RGB (${x.hue}°)`,hue:x.hue,sat:x.sat,hex:x.hex,color:x.hex})}else{const k=this.state.white.kelvin;this.presetManager.addCustomPreset({type:'white',name:`White ${k}K`,kelvin:k,color:LumaWhiteDial.getKelvinColor(k)})}}
  updateRgbPreview(c){this.colorSwatch.style.backgroundColor=c.hex;this.hexCode.textContent=c.hex;this.colorDetails.innerHTML=`H: ${c.hue}&deg; &bull; S: ${c.sat}%`}
  updateWhitePreview(t){this.kelvinValue.textContent=`${t.kelvin} K`;this.kelvinLabel.textContent=t.label;this.miredValue.textContent=`${t.mireds} Mireds`}
  updateAmbientGlow(c){this.ambientGlow.style.background=this.state.power==='OFF'?'transparent':`radial-gradient(circle, ${c} 0%, rgba(10,12,18,0) 70%)`}
  async togglePower(){const next=this.state.power==='ON'?'OFF':'ON';const d=await this.send('/api/power',{state:next});if(d.success){this.state.power=next;this.updatePowerUI(next)}}
  updatePowerUI(s){this.powerBtn.className=`power-toggle-btn ${s==='ON'?'on':'off'}`;this.powerBtnText.textContent=s==='ON'?'Bulb is ON':s==='OFF'?'Bulb is OFF':'Set bulb ON';this.updateAmbientGlow(this.state.mode==='rgb'?this.state.rgb.hex:LumaWhiteDial.getKelvinColor(this.state.white.kelvin))}
  async testConnection(show){if(this.mockMode){this.setConnectionStatus('mock','Mock Active','Simulated');if(show)this.showDiagnostic('success','Mock mode','Commands are simulated.');return}this.setConnectionStatus('connecting','Checking…',this.bulbIp);try{const r=await fetch('/api/test',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({ip:this.bulbIp})});const d=await r.json();if(d.success){this.setConnectionStatus('online','Connected',this.bulbIp);if(show)this.showDiagnostic('success','TCP port reachable',d.message)}else{this.setConnectionStatus('offline','Unavailable',this.bulbIp);if(show)this.showDiagnostic('error','Connection failed',d.error||d.message)}}catch(e){this.setConnectionStatus('offline','Server error',this.bulbIp);if(show)this.showDiagnostic('error','Local server error',e.message)}}
  async scanLocalNetwork(){this.scanNetworkBtn.disabled=true;this.scanResultsList.textContent='Scanning local subnet…';try{const r=await fetch('/api/scan');const d=await r.json();this.scanResultsList.replaceChildren();if(!d.devices?.length){this.scanResultsList.textContent='No devices found. Ensure laptop is connected to the bulb network.';return}for(const dev of d.devices){const row=document.createElement('div');row.className='device-item';const label=document.createElement('span');label.className='device-ip';label.textContent=`${dev.ip} · ${dev.port}`;const use=document.createElement('button');use.className='use-ip-btn';use.textContent='Use IP';use.onclick=()=>{this.bulbIp=dev.ip;this.bulbIpInput.value=dev.ip;this.ipBadge.textContent=dev.ip;this.testConnection(true)};row.append(label,use);this.scanResultsList.append(row)}}catch(e){this.scanResultsList.textContent=`Scan error: ${e.message}`}finally{this.scanNetworkBtn.disabled=false}}
  showDiagnostic(type,status,message){this.diagStatus.className=`diag-status ${type}`;this.diagStatus.textContent=status;this.diagMessage.textContent=message;this.testResultBox.hidden=false}
  setConnectionStatus(state,label,ip){this.statusLabel.textContent=label;this.ipBadge.textContent=ip||this.bulbIp||'No IP';this.statusDot.className=`status-indicator ${state==='online'?'online':state==='connecting'?'connecting':state==='mock'?'mock':''}`}
  openSettings(){this.settingsModal.classList.add('open')}closeSettings(){this.settingsModal.classList.remove('open')}
  rgbToHsv(r,g,b){r/=255;g/=255;b/=255;const max=Math.max(r,g,b),min=Math.min(r,g,b),d=max-min;let h=0;if(d){if(max===r)h=((g-b)/d)%6;else if(max===g)h=(b-r)/d+2;else h=(r-g)/d+4;h*=60;if(h<0)h+=360}return{h:Math.round(h),s:max?Math.round(d/max*100):0}}
}
document.addEventListener('DOMContentLoaded',()=>{window.lumaApp=new LumaApp()});
