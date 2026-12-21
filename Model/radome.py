"""Fictional short-range radar assembly. Fixed spindle and replaceable RF cap."""
def fit_radome():
    part('Radome',(0,0,2.997),'Mast')
    def turned(n,table,finish,N=48,cap=True):
        return rings(n,[[(r*cos(a),r*sin(a),z) for a in span(0,2*pi,N)[:-1]]
                     for r,z in table],finish,cap)
    # Isolated mounting spindle above the moving hub and retention nut.
    turned('Fixed spindle',[(.039,2.841),(.039,2.908),(.058,2.915),(.059,2.929)],'Parker',32)
    turned('Spindle seal',[(.061,2.916),(.062,2.921),(.061,2.923)],'Rubber',32)
    turned('Array carrier',[(.06,2.923),(.109,2.931),(.159,2.94),(.185,2.945),(.186,2.951)],'Gunmetal')
    turned('Lower edge seal',[(.182,2.948),(.194,2.952),(.195,2.957)],'Rubber')
    # Low lenticular cap. Edge, seam and drain recesses break up the surface;
    # neither glass nor a rotating antenna is exposed.
    turned('Radome skirt',[(.191,2.956),(.204,2.957),(.217,2.962),(.222,2.971),(.223,2.987)],'Carbon',64)
    turned('Split line',[(.223,2.986),(.2235,2.989),(.223,2.991)],'Rubber',64)
    turned('Composite cap',[(.222,2.99),(.224,2.991),(.224,2.997),(.221,3.005),(.214,3.013),
                     (.204,3.02),(.18,3.031),(.14,3.041),(.098,3.047),(.038,3.051),(.013,3.0515)],'Carbon',64)
    for j in range(12):
        a=(j+.5)*pi/6
        P=V((.175*cos(a),.175*sin(a),2.945))
        rod('Captive bolt',P-V((0,0,.003)),P+V((0,0,.002)),.0047,'Parker',7)
    for a in (-1,1):
        P=V((.191*a,.041,2.958))
        rod('Drain',P,P+V((0,0,-.004)),.0043,'Rubber',9)
fit_radome()
