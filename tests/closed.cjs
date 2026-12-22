const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');

const root=path.join(__dirname,'..','Mod/HaxBayDoors/Assets');
const read=rel=>JSON.parse(fs.readFileSync(path.join(root,rel))).$Value;
const group=read('BayDoor/BayDoor_Group.def').Guid;
const kinds=['BayDoor','FabricationBay'].map((key,index)=>{
    const kind=read(key+'/'+key+'_Kind.def');
    assert.deepEqual(kind.BlockGroups.map(g=>g.Value),[group]);
    assert.equal(kind.OrderingPriority,index+1);
    return kind.Guid;
});
const sizes=['254cdfd1-5bbb-470c-b240-1810df783408','6674b26c-6e57-4469-98a2-4235ea120d96'];
const stack=sizes.map(()=>[]);
for (const key of ['BayDoor', 'FabricationBay', 'BayDoorSmall', 'FabricationBaySmall']) {
    const dir = path.join(__dirname, '..', 'Mod/HaxBayDoors/Assets', key, 'Geometry');
    function hulls(name) {
        const doc = JSON.parse(fs.readFileSync(path.join(dir, name + '_collision.gltf')));
        const bin = fs.readFileSync(path.join(dir, doc.buffers[0].uri));
        return doc.nodes.map(node => {
            const accessor = doc.accessors[doc.meshes[node.mesh].primitives[0].attributes.POSITION];
            const view = doc.bufferViews[accessor.bufferView];
            return node.translation.map((centre, axis) => {
                const points = Array.from({length: accessor.count}, (_, i) =>
                    bin.readFloatLE(view.byteOffset + 12*i + 4*axis) + centre - .125);
                return [Math.min(...points), Math.max(...points)];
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
    assert.equal(block.BlockKind,kinds[fab?1:0]);
    stack[i].push(block.BlockKind);
    assert.equal(def('Model').Model,'{G}'+read(key+'/Geometry/'+key+'.model.meta').AssetID);
    assert.equal(def('Binding').ServerComposite,def('ServerComposition').Guid);
    assert.equal(block.UIData.Icon,'{G}'+read(key+'/'+key+'_Icon.png.meta').AssetID);
    const edge=small?1:1.5, half=small?2.5:4.5;
    for(const {Value:dummy} of def('Model').Dummies.Changed){
        const {X,Y,Z}=dummy.Transform.Transform.Position;
        const conveyor=dummy.Name.startsWith('Conveyor');
        if(conveyor)assert.equal(Y-.125,.25-2*edge,"conveyor aligned with rear edge");
        const inset=conveyor?.5:dummy.Name.startsWith('BayInside')?.01:.25;
        assert.ok(Math.abs(Math.abs(X-.125)-edge-inset)<1e-6);
        assert.equal(Math.abs(Z-.125),conveyor?.25:half-.25);
    }
    assert.equal(closed.length, 5);
    assert.equal(frame.length, 4);
    assert.deepEqual(closed.slice(0, -1), frame);
    for (let x=.01-edge; x<edge; x+=.05) for (let z=.01-half; z<half; z+=.05) {
        const covers = h => h[0][0]<=x && x<=h[0][1] && h[2][0]<=z && z<=h[2][1];
        assert.equal(frame.some(covers), false);
        assert.equal(closed.some(covers), true);
    }
    assert.ok(closed.at(-1)[1][0]>0 && closed.at(-1)[1][1]<=.50001);
    if (fab) for (const wall of frame) {
        if(wall[0][0]===-edge && wall[0][1]===edge){
            assert.deepEqual(wall[1],[0,.5]);
            assert.deepEqual(wall[2].map(Math.abs).sort((a,b)=>a-b),[half,half+.5]);
            continue;
        }
        assert.ok(wall[0][1]<=-edge || wall[0][0]>=edge);
        assert.deepEqual(wall[2],[-half-.5,half+.5]);
        assert.deepEqual(wall[1],[-2*edge,.5]);
    }
    console.log('PASS', key, 'closed barrier covers opening and separate frame keeps it clear');
}
assert.equal(new Set(kinds).size,2);
assert.deepEqual(stack,[kinds,kinds]);
console.log('PASS one toolbar stack, two kinds per size, matching size pairs, switch and conveyor positions');
