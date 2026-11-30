"""Local HTTPS only. Credentials arrive on stdin, never saved; GETs and login only."""
import json, sys, ssl, urllib.request, urllib.error, urllib.parse, http.cookiejar, re
from pathlib import Path

accounts=json.load(sys.stdin)
base='https://localhost:7249'
results=[]
class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self,*args): return None
def client():
    return urllib.request.build_opener(urllib.request.HTTPSHandler(context=ssl._create_unverified_context()),urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()),NoRedirect())
def request(op,path,data=None):
    try: response=op.open(urllib.request.Request(base+path,data=data),timeout=25)
    except urllib.error.HTTPError as e: response=e
    return response.code,response.read().decode('utf-8'),response.headers
def check(role,path,status,expected):
    results.append(dict(role=role,path=path,status=status,expected=expected))
    if status != expected: raise RuntimeError(f'{role} {path}: HTTP {status}, esperado {expected}')
try:
    op=client()
    for path in ['/', '/Account/Login','/Account/Register','/Catalog','/Catalog/Mapa','/Catalog/MapData','/css/site.css','/css/variables.css']:
        status,body,_=request(op,path); check('publico',path,status,200)
        if path=='/Catalog':
            ids=re.findall(r'/Catalog/Details/(\d+)',body)
            if ids:
                path='/Catalog/Details/'+ids[0]; status,_,_=request(op,path); check('publico',path,status,200)
    for entry in accounts:
        role=entry['role']; op=client()
        status,html,_=request(op,'/Account/Login')
        token=re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"',html)[1]
        payload=urllib.parse.urlencode({'Correo':entry['email'],'Contrasena':entry['password'],'__RequestVerificationToken':token}).encode()
        status,_,_=request(op,'/Account/Login',payload); check(role,'POST login',status,302)
        paths=['/Dashboard?role='+role,'/Profile','/Reservas?role='+role]
        if role in ['propietario','encargado']: paths+=['/Inventario']
        if role=='propietario': paths+=['/Barberias','/Estadisticas','/Bajas?tipo=horarios']
        if role=='cliente': paths+=['/Reservas/Create']
        for path in paths:
            status,_,_=request(op,path); check(role,path,status,200)
    print(f'Publicacion HTTPS: {len(results)} comprobaciones aprobadas; cuatro logins y paneles. Sin escrituras de negocio.')
finally:
    Path('docs/resultado-defensa-http-2026-11-23.json').write_text(json.dumps(results,indent=2),encoding='utf-8')
