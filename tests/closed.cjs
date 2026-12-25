const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');

const root=path.join(__dirname,'..','Mod/HaxBayDoors/Assets');
const read=rel=>JSON.parse(fs.readFileSync(path.join(root,rel))).$Value;
const labels=JSON.parse(fs.readFileSync(path.join(root,'HaxBayDoors.loc-texts'),'utf8'));
const group=read('BayDoor/BayDoor_Group.def').Guid;
const runtime=fs.readFileSync(path.join(__dirname,'../Plugin/Bays.cs'),'utf8');
const families=['BayDoor','FabricationBay','BayDoorShort','FabricationBayShort'];
const kinds=families.map((key,index)=>{
    const kind=read(key+'/'+key+'_Kind.def');
    assert.deepEqual(kind.BlockGroups.map(g=>g.Value),[group]);
    assert.equal(kind.OrderingPriority,index+1);
    return kind.Guid;
});
const sizes=['254cdfd1-5bbb-470c-b240-1810df783408','6674b26c-6e57-4469-98a2-4235ea120d96'];
const stack=sizes.map(()=>[]);
const doorFootprints=new Map();
for (const key of [...families,...families.map(k=>k+'Small')]) {
    const dir = path.join(__dirname, '..', 'Mod/HaxBayDoors/Assets', key, 'Geometry');
    function hulls(name, origin=.125) {
        const doc = JSON.parse(fs.readFileSync(path.join(dir, name + '_collision.gltf')));
        const bin = fs.readFileSync(path.join(dir, doc.buffers[0].uri));
        return doc.nodes.map(node => {
            const accessor = doc.accessors[doc.meshes[node.mesh].primitives[0].attributes.POSITION];
            const view = doc.bufferViews[accessor.bufferView];
            return node.translation.map((centre, axis) => {
                const points = Array.from({length: accessor.count}, (_, i) =>
                    bin.readFloatLE(view.byteOffset + 12*i + 4*axis) + centre - origin);
                return [Math.min(...points), Math.max(...points)].map(n=>+n.toFixed(6));
            });
        });
    }
    const closed = hulls(key), frame = hulls('Frame');
    const fab=key.startsWith('Fabrication'), small=key.endsWith('Small');
    const def=part=>read(key+'/'+key+'_'+part+'.partialdef').Manipulator;
    const block=def('Block');
    const placement=read((small?'Small':'Large')+'Placement.def');
    assert.equal(block.PlacerDefinition,placement.Guid);
    const i=sizes.indexOf(placement.SizeGroup);
    assert.equal(i,small?0:1);
    const short=key.includes('Short');
    assert.equal(block.BlockKind,kinds[(short?2:0)+(fab?1:0)]);
    const asset=name=>read(key+'/Geometry/'+name+'.model.meta').AssetID;
    assert.ok(runtime.includes(`[new("${block.Guid}")]=new(${fab},new("${asset('Frame')}"),new("${asset('Leaf')}"),new("${def('ServerComposition').Guid}"),${small},${short})`),key+' runtime model mapping');
    stack[i].push(block.BlockKind);
    assert.equal(def('Model').Model,'{G}'+read(key+'/Geometry/'+key+'.model.meta').AssetID);
    assert.equal(def('Binding').ServerComposite,def('ServerComposition').Guid);
    assert.equal(block.UIData.Icon,'{G}'+read(key+'/'+key+'_Icon.png.meta').AssetID);
    const edge=small?6.5/6:1.5, half=small?(short?2:3.25):(short?2.75:4.5), rail=small?1/6:.25;
    const width=small?2.5:3.5, length=small?(short?5:7.5):(short?6.5:10), depth=small?2.5:3;
    assert.equal(half-(short?2:3)*(small?2:2.5)/2,small?(short?0:.25):(short?.25:.75));
    // Compare the actual rail, beam and door boundaries across each pair, ignoring pit depth.
    const footprint=[...frame.slice(0,4),closed.at(-1)].map(([x,y,z])=>[x,z]);
    if(fab) assert.deepEqual(footprint,doorFootprints.get(key.replace('FabricationBay','BayDoor')),key+' matches outward doors');
    else doorFootprints.set(key,footprint);
    const leaf=hulls('Leaf',0);
    assert.equal(leaf.length,1);
    assert.deepEqual(leaf[0][2],[-half+.003,half-.003],key+' moving collider length');
    for(const part of [key,'Frame','Leaf']){
        const model=read(key+'/Geometry/'+part+'.model');
        const paint='PaintedMetalColorable';
        assert.ok(model.MaterialAssignments.some(m=>m.MaterialName===paint) &&
                  model.GeometryAssets[0].UsedMaterials.includes(paint),key+' '+part+' paintable skin');
    }
    assert.equal(length-2*half,1,"two 0.5 m end beams");
    assert.equal((width/.5)%2,1,'one centered half-meter cell');
    for(const sign of [-1,1]){
        const side=frame.find(w=>w[0][0]===sign*width/2 || w[0][1]===sign*width/2);
        assert.ok(side,key+' outer frame width');
        assert.deepEqual(side[0].map(Math.abs).sort(),[+edge.toFixed(6),width/2]);
        assert.deepEqual(side[2],[-length/2,length/2]);
    }
    if(!small) {
        assert.equal(edge-2.5/2,.25);
    }
    assert.ok(labels[block.UIData.Name].endsWith((small?'2.167':'3')+' × '+half*2+' m'),key+' opening label');
    const dummies=def('Model').Dummies;
    const remaining=new Map();
    if(fab) for(const end of [-1,1]){
        // Centers and mating normals from the collision geometry of the two rails and lintels.
        for(const y of [.25-depth,.25]) for(const z of [.25-length/2,(length*2)%2?0:.25,length/2-.25]){
            remaining.set([end*width/2,y,z].join(),[end,0,0]);
        }
        remaining.set([0,.25,end*length/2].join(),[0,0,end]);
        remaining.set([0,0,end*(length/2-.25)].join(),[0,-1,0]);
        for(const side of [-1,1]){
            remaining.set([side*(width/2-.5),.25-depth,end*(length/2-.25)].join(),[-side,0,0]);
        }
    }
    assert.equal(new Set(dummies.Keys).size,dummies.Changed.length);
    for(const [i,{Value:dummy,Index}] of dummies.Changed.entries()){
        assert.equal(Index,i);
        const {X,Y,Z}=dummy.Transform.Transform.Position;
        const conveyor=dummy.Name.startsWith('Conveyor');
        const typeIsPort=dummy.Type==='29d45e5b-2ddf-4ba5-9031-885260550947';
        assert.equal(typeIsPort,conveyor);
        if(conveyor){
            const pos=[X-.125,Y-.125,Z-.125].join();
            assert(remaining.has(pos),key+' duplicate or misplaced port '+pos);
            assert.deepEqual(dummy.Scale,{X:.5,Y:.5,Z:.05});
            const {X:x,Y:y,Z:z,W:w}=dummy.Transform.Transform.Orientation;
            assert(Math.abs(x*x+y*y+z*z+w*w-1)<1e-6);
            const normal=[-2*(x*z+w*y),2*(w*x-y*z),2*(x*x+y*y)-1];
            assert(normal.every((v,j)=>Math.abs(v-remaining.get(pos)[j])<1e-6),dummy.Name+' mating direction');
            remaining.delete(pos);
            continue;
        }
        const inside=dummy.Name.startsWith('BayInside');
        const inset=inside?.01:rail*.75;
        if(!inside)assert.ok(inset+dummy.Scale.X/2<=rail);
        assert.ok(Math.abs(Math.abs(X-.125)-edge-inset)<1e-6);
        assert.equal(Math.abs(Z-.125),length/2-.75);
    }
    assert.equal(remaining.size,0,key+' missing conveyor faces');
    const count=fab?8:4;
    assert.equal(closed.length, count+1);
    assert.equal(frame.length, count);
    assert.deepEqual(closed.slice(0, -1), frame);
    for (let x=.01-edge; x<edge; x+=.05) for (let z=.01-half; z<half; z+=.05) {
        const covers = h => h[0][0]<=x && x<=h[0][1] && h[2][0]<=z && z<=h[2][1];
        assert.equal(frame.some(covers), false);
        assert.equal(closed.some(covers), true);
    }
    assert.ok(closed.at(-1)[1][0]>0 && closed.at(-1)[1][1]<=.50001);
    const barrier=closed.at(-1)[1];
    assert.ok(Math.abs((barrier[0]+barrier[1])/2-(fab?.462:small?.5-.056*2/3:.444))<.00001);
    for (const wall of frame.slice(0,4)) {
        if(wall[0][0]<0 && wall[0][1]>0){
            assert.deepEqual(wall[1],[0,.5]);
            assert.deepEqual(wall[2].map(Math.abs).sort((a,b)=>a-b),[half,length/2]);
            continue;
        }
        assert.ok(wall[0][1]<=-edge+1e-6 || wall[0][0]>=edge-1e-6);
        assert.deepEqual(wall[2],[-length/2,length/2]);
        assert.deepEqual(wall[1],[fab?-depth:0,.5]);
    }
    if(fab) {
        const columns=small?3:5, rows=2*depth;
        const inside=(h,x,y,z)=>[x,y,z].every((c,i)=>h[i][0]<c&&c<h[i][1]);
        for(const end of [-1,1]) {
            for(let x=0;x<columns+2;x++)for(let y=0;y<2*depth+1;y++){
                // Check both edges of each half-meter cell, including the
                // full thickness where the added posts meet the side rails.
                const open=x>=1&&x<=columns&&y>=1&&y<=rows;
                for(const dx of [.001,.499])for(const dy of [.001,.499])for(const dz of [.001,.499]){
                    const solid=frame.some(h=>inside(h,-width/2+x*.5+dx,.5-y*.5-dy,end*(half+dz)));
                    assert.equal(solid,!open,key+' end '+end+' column '+x+' row '+y);
                }
            }
        }
        for(const part of frame.slice(4))assert.ok(part[2][0]>=half || part[2][1]<=-half);
        console.log('PASS',key,columns+' × '+rows,'half-meter cells clear at both ends');
    }
    console.log('PASS', key, 'closed barrier covers opening and separate frame keeps it clear');
}
assert.equal(new Set(kinds).size,4);
assert.deepEqual(stack,[kinds,kinds]);
console.log('PASS one toolbar stack, four kinds per size, matching size pairs, switch and conveyor positions');
