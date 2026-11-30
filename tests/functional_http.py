"""Solo GET y POST inválidos: no crea/modifica registros. Servidor de prueba en 7243."""
import urllib.request, urllib.error, urllib.parse, ssl, http.cookiejar, re
class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self,*args): return None
jar = http.cookiejar.CookieJar()
client = urllib.request.build_opener(urllib.request.HTTPSHandler(context=ssl._create_unverified_context()), urllib.request.HTTPCookieProcessor(jar), NoRedirect())
def request(path, fields=None):
    data = None if fields is None else urllib.parse.urlencode(fields).encode()
    try: result = client.open(urllib.request.Request('https://localhost:7243'+path, data=data),timeout=20)
    except urllib.error.HTTPError as error: result = error
    return result.code, result.read().decode('utf-8'), result.headers
for path in ['/', '/Account/Login', '/Account/Register', '/Catalog', '/Catalog?Texto=a&Ubicacion=La+Paz&Servicio=corte&Minima=1', '/Catalog?Page=0']:
    code, body, headers = request(path)
    assert code==200,(path,code)
    assert 'frame-ancestors' in headers.get('Content-Security-Policy','')
    print('GET',path,code)
code, body, _ = request('/Catalog')
ids = re.findall(r'href="/Catalog/Details/(\d+)"', body)
assert ids, 'Se esperaba catálogo real disponible'
for id in ids:
    assert request('/Catalog/Details/'+id)[0]==200
print('Detalles públicos reales:',len(ids))
for path in ['/Dashboard','/Profile','/Barberias','/Barberias/Create','/Sucursales','/Servicios/Create?barberiaId=1','/Ofertas/Edit?sucursalId=1','/Assignments?sucursalId=1','/Account/BecomeOwner']:
    code, _, headers = request(path)
    assert code==302 and '/Account/Login' in headers.get('Location',''),(path,code)
print('9 rutas privadas: acceso anónimo rechazado')
assert request('/Account/Register', {'Correo':'invalid'})[0]==400
code, body, _ = request('/Account/Register')
token = re.search(r'name="__RequestVerificationToken" type="hidden" value="([^"]+)"',body)
assert token, 'Falta antiforgery'
# Todos los campos requeridos son inválidos: jamás usar este test para un registro válido.
code, body, _ = request('/Account/Register', {'__RequestVerificationToken':token[1], 'Nombre':'', 'Apellido':'', 'Correo':'not-an-email','Contrasena':'short','Confirmacion':'different','Rol':'propietario'})
assert code==200 and 'validation-summary-errors' in body
assert 'value="short"' not in body and 'value="different"' not in body
print('Registro inválido: errores de servidor, contraseña no reflejada, sin escritura')
code, body, _ = request('/Account/Login?returnUrl=https%3A%2F%2Fevil.example')
assert code==200 and 'value="https://evil.example"' not in body
for path in ['/Account/Logout','/Account/BecomeOwner']:
    assert request(path,{})[0] in [302,400]
print('Retorno externo descartado; acciones privadas exigen autenticación/antiforgery')
