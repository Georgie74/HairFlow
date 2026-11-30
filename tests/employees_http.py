"""Lectura pública y rechazos anónimos. No envía escrituras válidas."""
import urllib.request, urllib.error, urllib.parse, ssl, re, datetime, html
class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self,*args): return None
client=urllib.request.build_opener(urllib.request.HTTPSHandler(context=ssl._create_unverified_context()),NoRedirect())
def request(path,data=None):
    try:r=client.open(urllib.request.Request('https://localhost:7243'+path,data=data),timeout=20)
    except urllib.error.HTTPError as e:r=e
    return r.code,r.read().decode('utf-8'),r.headers
for path in ['/Empleados?sucursalId=1','/Agenda?empleadoId=1','/Agenda/Mine','/Habilidades?empleadoId=1','/HorariosSucursal?sucursalId=1']:
    code,_,h=request(path)
    assert code==302 and '/Account/Login' in h.get('Location',''),(path,code)
print('5 rutas de empleados/agenda/habilidades/horarios exigen autenticación')
for path in ['/Empleados/Edit?sucursalId=1','/Agenda/Edit?empleadoId=1','/Habilidades?empleadoId=1','/Habilidades/Remove?empleadoId=1','/HorariosSucursal/Edit?sucursalId=1']:
    code,_,_=request(path,b'')
    assert code in (302,400),(path,code)
print('5 POST anónimos rechazados, sin escrituras')
code,body,_=request('/Catalog')
assert code==200
shops=re.findall(r'href="(/Catalog/Details/[^"?]+)"',body)
count=0
for shop in shops:
    code,body,_=request(html.unescape(shop));assert code==200
    for link in re.findall(r'href="(/Disponibilidad[^"]+)"',body):
        link=html.unescape(link)
        code,form,_=request(link);assert code==200,(link,code)
        def choice(name):
            m=re.search(r'<select[^>]*name="'+name+r'"[^>]*>(.*?)</select>',form,re.S)
            assert m,name
            return re.findall(r'<option[^>]*value="(\d+)"',m.group(1))
        employees,offers=choice('EmpleadoId'),choice('OfertaId')
        if employees and offers:
            query=urllib.parse.urlencode(dict(EmpleadoId=employees[0],OfertaId=offers[0],Fecha=str(datetime.date.today()+datetime.timedelta(days=7))))
            code,result,_=request(link+'&'+query);assert code==200 and 'Horarios disponibles' in result,(code,link)
        count+=1
assert count>0
assert request('/Disponibilidad?sucursalId=-1')[0]==404
print('Disponibilidad pública: formularios y consultas reales correctos en',count,'sucursales; sucursal inexistente rechazada')
