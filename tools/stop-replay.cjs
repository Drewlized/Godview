// Compare the saved stop-replay artifact with its source stream comparison.
// Report only aggregates and clip IDs. Never dispatch transcript text.
const assert=require("node:assert/strict");
const fs=require("node:fs");
const manifest=require("../tests/stop-replay/source.json");
const methods=["Zip","Raw","Padded"];
const stopPrompts=new Set(["stop","wait stop","cancel that"]);

function inspect(data,baseline,source=manifest){
  assert.equal(data.run,source.run,"Wrong source run");
  assert.equal(data.sha256,source.sha256,"Wrong audio checksum");
  const positives=baseline.current.flatMap((r,i)=>
    ["command","babble"].includes(r.Kind) && stopPrompts.has(r.Expected)?[i]:[]);
  assert.equal(positives.length,36,"Missing source prompts");
  const negatives=[-2,2].flatMap(rate=>source.controls.map(text=>({text,kind:"negative "+rate})));
  assert.equal(data.rows.length,positives.length+negatives.length,"Incomplete replay");
  const positive=[],negative=[];
  for(const [i,row] of data.rows.entries()){
    assert(Number.isSafeInteger(row.Samples) && row.Samples>0,"Invalid sample count");
    for(const key of methods){
      const d=row[key];
      assert(typeof d?.Words==="string" && typeof d.Stop==="boolean" &&
        Number.isFinite(d.Ms) && d.Ms>=0,"Invalid decoder measurement");
    }
    const expected=i<positives.length;
    assert.equal(row.Expected,expected,"Invalid target");
    if(expected){
      const id=positives[i], input=baseline.current[id];
      assert.equal(row.Index,id,"Mismatched positive index");
      assert.equal(input.Control.ClipIndex,id,"Unpaired control");
      assert.equal(row.Input.text,input.Expected);
      assert.equal(row.Input.kind,input.Kind);
      assert.equal(row.Samples,Math.round(input.Audio*16000),"Duration mismatch");
      positive.push(row);
    }else{
      const j=i-positives.length;
      assert.equal(row.Index,baseline.current.length+j,"Mismatched negative index");
      assert.deepEqual(row.Input,{...negatives[j],file:"control-"+j+".wav"},"Mismatched negative control");
      negative.push(row);
    }
  }
  function summary(rows,key){
    const t=rows.map(r=>r[key].Ms).sort((a,b)=>a-b);
    const half=t.length>>1;
    return {n:t.length,classifiedStop:rows.filter(r=>r[key].Stop).length,
      medianMs:(t[half]+t[(t.length-1)>>1])/2,p95Ms:t[Math.ceil(.95*t.length)-1]};
  }
  const ids=predicate=>positive.filter(predicate).map(r=>r.Index);
  return {
    byDecoder:Object.fromEntries(methods.map(k=>[k,{requests:summary(positive,k),controls:summary(negative,k)}])),
    changedLive:ids(r=>r.Zip.Words!==baseline.current[r.Index].Heard),
    changedFinal:ids(r=>r.Raw.Words!==baseline.current[r.Index].Control.Heard),
    paddingGains:ids(r=>!r.Raw.Stop && r.Padded.Stop),
    paddingLosses:ids(r=>r.Raw.Stop && !r.Padded.Stop),
    neitherLiveNorFinal:ids(r=>!r.Zip.Stop && !r.Raw.Stop)
  };
}

const read=file=>JSON.parse(fs.readFileSync(file,"utf8"));
const data=read(process.argv[2]), baseline=read(process.argv[3]);
const result=inspect(data,baseline);
if(process.argv.includes("--check")){
  for(const mutate of [
    d=>d.rows.pop(),d=>d.rows[0].Index++,d=>d.rows[0].Samples++,
    d=>d.rows[0].Raw.Ms=NaN,d=>d.rows[1].Padded.Stop=1,
    d=>d.rows.at(-1).Input.text="altered",d=>d.sha256="wrong"]){
    const broken=structuredClone(data);
    mutate(broken);
    assert.throws(()=>inspect(broken,baseline),assert.AssertionError);
  }
}
console.log(JSON.stringify(result,null,2));
