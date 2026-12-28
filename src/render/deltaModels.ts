import type {Shape} from './models';

const cream='#ede5d3',metal='#5c7077',brick='#ad5b42',teal='#35887e',glass='#8baeb4',red='#c83e31';
export const deltaModels:Record<string,(s:Shape)=>void>={
  turm(s){
    s.cyl(3.2,2.1,17,0,.2,0,brick,16,1).cyl(2.4,6,4,0,17,0,cream,20)
      .cyl(6,6,5,0,21,0,cream,20,1).cyl(6.25,6.25,.55,0,25.9,0,teal,20)
      .cyl(6.4,.4,3.8,0,26.45,0,metal,20).cyl(.14,.08,4,0,30,0,cream,6)
      .box(2,3,.6,0,.2,3,metal).tree(-5,5).tree(5,-4);
    for(let i=0;i<12;i++)s.cyl(.16,.16,5.1,6*Math.cos(i*Math.PI/6),21,6*Math.sin(i*Math.PI/6),teal,5);
  },
  bio(s){
    s.box(16,10,19,-9,.2,-3,brick,1).gable(16,4,19,-9,10.2,-3,metal,brick,'z');
    for(const z of [-8,5])s.cyl(6,6,5,9,.2,z,teal,18).dome(6,9,5.2,z,cream,.65);
    s.cyl(1.2,.7,24,-2,.2,-11,metal,10).box(10,4,5,-10,.2,9,cream,3);
  },
  waerme(s){
    s.box(24,7,12,-4,.2,-7,cream,1,metal).box(10,10,18,12,.2,-3,glass,4);
    for(let i=0;i<5;i++){
      const x=-14+i*4;
      s.cyl(1.8,1.8,6,x,.2,4,metal,12).cyl(1.94,1.94,.5,x,5,4,teal,12);
      s.box(.5,.5,6,x,3,9,teal);
    }
    s.box(30,.6,.8,-1,3,12,teal);
  },
  filter(s){
    for(const x of [-16,-2,12]) for(const z of [-7,6]){
      s.box(13,.55,12,x,.2,z,cream).box(12,.1,11,x,.75,z,teal);
      for(let j=0;j<4;j++)s.box(2,.55,9,x-4+j*2.7,.85,z,j%2?'#7b9641':'#9faf54');
    }
    s.box(4,4,12,21,.2,-5,brick,1,metal).tree(21,8);
  },
  kita(s){
    for(let j=0;j<3;j++){
      const x=-6.5+j*6.5;
      s.box(6.4,4,12,x,.2,-3,[teal,'#eaaa4c',brick][j],1).gable(6.4,2,12,x,4.2,-3,metal,cream,'z',.16);
    }
    s.box(18,.22,6,0,.2,7,'#adbf65').tree(-8,7).tree(8,7).cyl(2,2,.4,2,.42,7,'#e3bf79');
    for(const x of [-5,-3])s.box(.15,2.5,.15,x,.4,7,red);
    s.box(2.2,.15,.15,-4,2.9,7,red);
  },
  bibliothek(s){
    s.box(27,4.4,15,0,.2,-2,glass,3).box(29,7,16,0,4.6,-2,cream,4,teal);
    for(let x=-14;x<=14;x+=1.4)s.box(.21,7.3,1,x,4.5,6.3,'#b5865c');
    s.box(12,.45,4,0,4,7,metal).box(17,2,7,-4,11.6,-4,glass,4).tree(-12,9).tree(12,9);
  },
  rettung(s){
    s.box(20,5,10,0,.2,-1,cream,1,metal).box(21,.5,11,0,5,-1,red);
    for(const x of [-7,-2])s.box(4,3.6,.25,x,.2,4,metal,4);
    s.box(2.6,.66,.3,6,2.2,4,red).box(.66,2.6,.3,6,1.2,4,red);
  },
  revier(s){
    s.box(34,5,19,0,.2,-3,cream,1).box(34,1,19,0,5.2,-3,'#284984')
      .box(19,13,16,-7,6.2,-3,glass,4,metal).box(9,.5,5,-4,4,9,metal)
      .cyl(.22,.08,12,-9,19.2,-4,metal,6);
    for(let x=5;x<17;x+=2.6)s.box(.1,.04,5,x,.21,12,cream);
  },
  loeschzug(s){
    s.box(34,7,16,0,.2,-3,red,1,metal).box(7,25,7,-13,.2,-7,brick,1).box(8,1,8,-13,25,-7,cream);
    for(let x=-14;x<=14;x+=5.5)s.box(4.5,5,.28,x,.2,5,metal,4).box(4.5,.4,.4,x,5.3,5,cream,2);
    s.box(13,5,12,8,7.2,-4,cream,1);
  },
  sport(s){
    for(let i=0;i<10;i++)s.box(4,.15,22,-18+i*4,.2,0,i%2?'#4b974f':'#599e55');
    for(const z of [-10.5,10.5])s.box(39,.04,.14,0,.35,z,cream);
    for(const x of [-19.5,0,19.5])s.box(.14,.04,21,x,.35,0,cream);
    for(const x of [-19.5,19.5]){
      for(const z of [-3,3])s.box(.18,2.5,.18,x,.35,z,cream);
      s.box(.18,.18,6.2,x,2.85,0,cream);
      for(const z of [-13,13])s.cyl(.2,.15,14,x,.2,z,metal,6).box(3,1,.6,x,14,z,cream,2);
    }
    for(let i=0;i<4;i++)s.box(26,.7+i*.65,1,0,.2,-11.7-i,metal);
  },
  bad(s){
    s.box(38,.1,30,0,.2,0,'#83a869').box(29,.28,17,-4,.3,-3,cream).box(27,.08,15,-4,.58,-3,'#3bafc3');
    for(let i=0;i<5;i++)s.box(25,.05,.13,-4,.66,-9+i*3,'#e8c54b');
    s.box(6,4,23,15,.3,-2,cream,3,teal);
    for(let x=-14;x<11;x+=6)s.cyl(.08,.08,2.5,x,.3,10,metal,5).cyl(2,0,.9,x,2.8,10,brick,10).box(1,.4,3,x+1,.3,9,cream);
  },
  pavillon(s){
    s.box(23,.12,23,0,.2,0,'#80985b').box(3,.08,13,0,.32,5,cream).cyl(5,5,.48,0,.32,-1,cream,8);
    for(const x of [-3,3])for(const z of [-4,2])s.cyl(.21,.21,4,x,.8,z,brick,6);
    s.cyl(6,2,2,0,4.8,-1,metal,8).cyl(3.2,0,2,0,6.8,-1,teal,8);
    for(const x of [-8,8])for(const z of [-8,0,8])s.tree(x,z,1.4,.3,'#e2a99e');
  }
};
