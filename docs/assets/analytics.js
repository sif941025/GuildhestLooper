(() => {
  const $ = (id) => document.getElementById(id);
  const fmt = new Intl.NumberFormat('en-US');
  const zh = () => document.body.dataset.language === 'zh';
  const t = (en, zht) => zh() ? zht : en;
  const esc = (value) => String(value ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
  let data = null;
  let range = 7;

  function render() {
    if (!data) return;
    const repos = data.repositories || [];
    const totals = repos.reduce((a,r) => {
      a.all += Number(r.totalDownloads)||0;
      a.stable += Number(r.stableDownloads)||0;
      a.pre += Number(r.prereleaseDownloads)||0;
      a.releases += Number(r.releaseCount)||0;
      return a;
    }, {all:0,stable:0,pre:0,releases:0});
    $('total-downloads').textContent = fmt.format(totals.all);
    $('stable-downloads').textContent = fmt.format(totals.stable);
    $('prerelease-downloads').textContent = fmt.format(totals.pre);
    $('release-count').textContent = fmt.format(totals.releases);

    $('analytics-repositories').innerHTML = repos.map(r => {
      const stable = Number(r.stableDownloads)||0;
      const pre = Number(r.prereleaseDownloads)||0;
      const total = Number(r.totalDownloads)||0;
      const percent = total ? Math.round(stable/total*100) : 0;
      const latest = r.latestRelease || {};
      return '<article class="analytics-repo-card">' +
        '<div class="analytics-repo-top"><div class="analytics-repo-name">'+esc(r.name)+'</div><span class="analytics-repo-state">GITHUB RELEASES</span></div>'+
        '<div class="analytics-repo-total">'+fmt.format(total)+'</div><div class="analytics-repo-total-label">'+t('total asset downloads','累積附件下載')+'</div>'+
        '<div class="analytics-split"><span class="analytics-split-stable" style="width:'+percent+'%"></span><span class="analytics-split-prerelease" style="width:'+(100-percent)+'%"></span></div>'+
        '<div class="analytics-split-legend"><span>'+t('Stable ','正式版 ')+fmt.format(stable)+'</span><span>'+t('Beta / Testing ','Beta／Testing ')+fmt.format(pre)+'</span></div>'+
        '<div class="analytics-repo-meta"><span>★ '+fmt.format(r.stars)+' '+t('Stars','星標')+'</span><span>⑂ '+fmt.format(r.forks)+' '+t('Forks','分支')+'</span><span>'+fmt.format(r.releaseCount)+' '+t('releases','個版本')+'</span></div>'+
        '<div class="analytics-repo-latest">'+(latest.tag ? t('Latest: ','最新版本：')+esc(latest.tag)+' · '+esc(latest.name) : '')+'</div>'+
        '<a class="analytics-repo-link" href="https://github.com/'+esc(r.slug)+'/releases" target="_blank" rel="noopener noreferrer">'+t('View releases ↗','查看版本紀錄 ↗')+'</a></article>';
    }).join('');

    const releases = [];
    repos.forEach(r => (r.releases||[]).forEach(x => releases.push({
      project:r.name,slug:r.slug,tag:x.tag,name:x.name,prerelease:!!x.prerelease,
      downloads:Number(x.downloads)||0,publishedAt:x.publishedAt
    })));
    releases.sort((a,b) => b.downloads-a.downloads || String(b.publishedAt).localeCompare(String(a.publishedAt)));
    $('release-ranking').innerHTML = releases.slice(0,12).map(r =>
      '<tr><td>'+esc(r.project)+'</td><td><a href="https://github.com/'+esc(r.slug)+'/releases/tag/'+encodeURIComponent(r.tag)+'" target="_blank" rel="noopener noreferrer">'+esc(r.tag)+'</a></td>'+
      '<td><span class="analytics-channel '+(r.prerelease?'prerelease':'stable')+'">'+(r.prerelease?t('BETA / TESTING','預發布'):'STABLE')+'</span></td><td class="numeric">'+fmt.format(r.downloads)+'</td></tr>'
    ).join('');

    const stamp = new Date(data.capturedAt);
    $('analytics-updated').textContent = t('UPDATED ','更新時間 ')+stamp.toLocaleString(zh()?'zh-TW':'en-US',{timeZone:'Asia/Taipei',year:'numeric',month:'short',day:'numeric',hour:'2-digit',minute:'2-digit'})+' (UTC+8)';
    drawHistory(range);
  }

  function drawHistory(days) {
    if (!data) return;
    const all = (data.snapshots||[]).slice().sort((a,b)=>String(a.date).localeCompare(String(b.date)));
    const cutoff = new Date();
    cutoff.setDate(cutoff.getDate()-days);
    const selected = all.filter(x=>new Date(x.date+'T12:00:00+08:00')>=cutoff).slice(-(days+1));
    const chart = $('download-chart');
    if (selected.length < 2) {
      $('period-downloads').textContent = '—';
      $('history-caption').textContent = t('Historical trend will appear after the next daily snapshot.','下一次每日快照完成後，就會開始顯示歷史趨勢。');
      chart.innerHTML = '<div class="analytics-chart-empty"><span class="en">The first baseline is saved. The chart will fill in after the next daily snapshot.</span><span class="zh">已保存第一筆基準資料；下一次每日快照完成後就會開始出現趨勢。</span></div>';
      return;
    }
    const deltas = [];
    for (let i=1;i<selected.length;i++) deltas.push({date:selected[i].date,value:Math.max(0,Number(selected[i].totalDownloads)-Number(selected[i-1].totalDownloads))});
    const total = deltas.reduce((s,x)=>s+x.value,0);
    $('period-downloads').textContent = '+'+fmt.format(total);
    $('history-caption').textContent = t('Net downloads across '+deltas.length+' recorded day(s).','涵蓋 '+deltas.length+' 個已記錄日期的新增下載。');
    const w=860,h=220,l=22,r=18,top=18,bottom=40,ph=h-top-bottom,pw=w-l-r,max=Math.max(1,...deltas.map(x=>x.value));
    const gap=Math.min(10,pw/Math.max(1,deltas.length)*0.24);
    const bw=Math.max(2,(pw-gap*(deltas.length-1))/deltas.length);
    let svg='<svg viewBox="0 0 '+w+' '+h+'" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="'+t('Daily downloads','每日下載')+'"><line x1="'+l+'" y1="'+(top+ph)+'" x2="'+(w-r)+'" y2="'+(top+ph)+'" stroke="currentColor" opacity=".2"/>';
    deltas.forEach((d,i)=>{
      const x=l+i*(bw+gap), bh=Math.max(d.value?3:0,(d.value/max)*(ph-7)), y=top+ph-bh;
      svg+='<rect x="'+x.toFixed(2)+'" y="'+y.toFixed(2)+'" width="'+bw.toFixed(2)+'" height="'+bh.toFixed(2)+'" rx="2" fill="var(--accent)" opacity=".88"><title>'+esc(d.date)+': '+d.value+'</title></rect>';
      if(i===0||i===deltas.length-1||(deltas.length>10&&i%Math.ceil(deltas.length/5)===0))
        svg+='<text x="'+(x+bw/2).toFixed(2)+'" y="'+(h-13)+'" text-anchor="middle" fill="currentColor" opacity=".65" font-size="10" font-family="ui-monospace,monospace">'+esc(d.date.slice(5))+'</text>';
    });
    chart.innerHTML=svg+'</svg>';
  }

  document.querySelectorAll('[data-range]').forEach(button=>button.addEventListener('click',()=>{
    range=Number(button.dataset.range);
    document.querySelectorAll('[data-range]').forEach(b=>b.setAttribute('aria-pressed',String(b===button)));
    drawHistory(range);
  }));
  document.addEventListener('click',event=>{
    if(event.target.closest('[data-language-toggle]')) render();
  });
  fetch('../data/download-stats.json',{cache:'no-cache'})
    .then(response=>{if(!response.ok)throw new Error('HTTP '+response.status);return response.json();})
    .then(json=>{data=json;if(!(data.repositories||[]).length)throw new Error('No repository data');render();})
    .catch(error=>{
      $('analytics-updated').textContent=t('Unable to load statistics','無法載入統計資料');
      $('analytics-repositories').innerHTML='<p class="analytics-chart-empty">'+t('Statistics are temporarily unavailable.','目前無法取得統計資料。')+'</p>';
      $('release-ranking').innerHTML='<tr><td colspan="4" class="analytics-table-empty">'+esc(error.message)+'</td></tr>';
    });
})();