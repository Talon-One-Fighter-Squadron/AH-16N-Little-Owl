"""Neck overlap for the slung head. The lower folds tuck below the plate carrier.
The upper section is inside the helmet throughout pitch, nod, yaw and head roll.
"""
def gaiter():
    part('NeckSeal',(0,0,1.516),'Cabin')
    def row(z,w,d,back=0,amp=.002):
        def pt(t):
            wr=.0018*sin(t*4+33*z)+.0011*sin(7*t-17*z)
            return V(((w+wr)*cos(t),(d+wr)*sin(t)+.008+back,
                   1.516+z+amp*sin(2*t+.51+z*7)+.0015*cos(4*t+z*26)+.002*sin(t)))
        return [pt(i*math.tau/28) for i in range(28)]
    spec=[(-.135,.071,.069),(-.104,.084,.083),(-.07,.094,.09),
          (-.058,.098,.094,.002,.005),(-.048,.095,.092,.003,.007),
          (-.033,.099,.096,.004,.008),(-.027,.096,.093,.005,.009),
          (-.018,.093,.089,.006,.007),(-.011,.095,.091,.006,.007),
          (.002,.092,.09,.004,.004),(.03,.086,.084),(.068,.087,.081),(.102,.073,.074),(.134,.062,.053)]
    rings('Rolled neck gaiter',[row(*r) for r in spec],'Duck')
    for h,w,d in [(-.037,.098,.095),(-.022,.094,.09),(-.009,.093,.091)]:
        r=row(h,w+.001,d+.001,.005,.008)
        tube('Woven neckband',r,.0017,'Nylon',5,True)
    part('Cabin')
gaiter()
