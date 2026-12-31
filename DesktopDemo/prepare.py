"""Generate the desktop variant outside the VR asset database."""
from pathlib import Path
import shutil
root=Path(__file__).resolve().parent.parent
src=root/'DesktopDemo'
copy=root/'Builds/DesktopProject'
for sub in ['Assets','Packages','ProjectSettings']:
    shutil.copytree(root/sub,copy/sub,dirs_exist_ok=True)
assets=copy/'Assets'
scripts=assets/'Workshop/Scripts'
def adapt(name,changes):
    path=scripts/(name+'.cs')
    code=path.read_text()
    for before,after in changes:
        assert code.count(before)==1,before
        code=code.replace(before,after)
    path.write_text(code)
adapt('WorkshopKit',[
('public bool Held => grab.isSelected;', '''public bool Held { get; private set; }
        public void DockAt(Vector3 p){body.position=p;transform.position=p;} public void Take() {
            Held = true; body.isKinematic = true; PickedUp?.Invoke();
        }
        public void Drop() {
            Held=false; body.isKinematic=false; Released?.Invoke();
        }'''),
('if (!Held) return;', 'if (!Held) return; Held=false; if(!grab.isSelected)return;'),
('grab.enabled = available;', 'grab.enabled = false;')])
adapt('CareSupply',[
('public bool Held => Grab && Grab.isSelected;', '''public bool Held {get;private set;}
        public void Take() { Held=true; Feedback(.09f); Taken?.Invoke(this); }
        public void OpenPacket(){if(Held && !Ready){ Ready=true; wrapper.SetActive(false); opened.SetActive(true); Feedback(.18f); Unwrapped?.Invoke(this); }}
        public void Drop(){Held=false; Released?.Invoke(this);}
'''),
('if (Held) Grab.interactionManager','Held=false; if (Grab.isSelected) Grab.interactionManager'),
('Grab.enabled = available;', 'Grab.enabled = false;')])
adapt('CareBench',[('void Trigger(ActivateEventArgs args)','public void OpenDesktop() { if(!Open && kit.Held) requestOpen=true; }\n        void Trigger(ActivateEventArgs args)')])
adapt('WorkshopPanel',[('private Transform eyes;', 'public Transform eyes;'), ('private RectTransform panel;', 'public RectTransform panel;')])
for f,dest in [('DesktopPlayer.cs',scripts),('BuildDesktop.cs',assets/'Editor'),('Station.jslib',assets/'Plugins/WebGL')]:
    dest.mkdir(exist_ok=True,parents=True)
    shutil.copy(src/f,dest/f)
adapt('WorkshopIncident',[('private void Update()\n        {','private void Update()\n        {\n            if (Time.timeScale == 0) return;')])
