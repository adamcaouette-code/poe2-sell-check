import json,http.server,time,os
class H(http.server.BaseHTTPRequestHandler):
    def log_message(s,*a): pass
    def do_GET(s):
        ok=s.headers['X-API-Key']=='testkey'; o={"default_league":"conquerors-of-wraeclast","leagues":[{"id":"conquerors-of-wraeclast","label":"Conquerors of Wraeclast"}]} if ok else {"error":{"code":"unauthorized"}}
        b=json.dumps(o).encode(); s.send_response(200 if ok else 401); s.send_header('Content-Length',str(len(b))); s.end_headers(); s.wfile.write(b)
    def do_POST(s):
        q=json.loads(s.rfile.read(int(s.headers['Content-Length']))); t=q['item_text']
        open('/tmp/mock.log','a').write(f"{s.path} key={s.headers['X-API-Key']} league={q['league']} src={q['source']} len={len(t)} start={t[:18]!r}\n")
        if s.headers['X-API-Key']!='testkey': c,o=401,{"error":{"code":"unauthorized","message":"x"}}
        else:
            time.sleep(float(os.environ.get('MOCK_DELAY','0')))
            ms='increased Movement Speed' in t
            n=lambda p,simple,m:{"item_name":"x","price_exalts":p,"price_simple":simple,"mods":[{"pattern":"#% increased movement speed","value":m,"display":""},{"pattern":"# to maximum life","value":100}]}
            if 'Item Class: Boots' in t: nb=[n(900,'4d',30),n(40,'40e',0),n(1200,'5d',35)]; x=700 if ms else 60
            elif 'Item Class: Tablet' in t: nb=[n(240,'1d',0),n(260,'1d',0),n(480,'2d',0)]; x=300
            elif 'Item Class: Traps' in t: nb=[n(1241.8,'5d',0),n(970,'4d',0),n(1456,'6d',0)]; x=61.3
            elif 'Item Class: Crossbows' in t: nb=[n(1320,'120c',0),n(1320,'120c',0),n(1100,'100c',0)]; x=100
            else: nb=[n(1920,'8d',0),n(2400,'10d',0),n(1680,'7d',0)]; x=2000
            c,o=200,{"release":{"build_date":"2026-12-23","training_data_as_of":"2026-12-22T14:06:02+00:00"},"currency_conversions":{"divine_to_exalt":240,"chaos_to_exalt":11},"xgb":{"predictions":{"xgb":x}},"knn":{"neighbors":nb}}
        b=json.dumps(o).encode(); s.send_response(c); s.send_header('Content-Type','application/json'); s.send_header('Content-Length',str(len(b))); s.end_headers(); s.wfile.write(b)
http.server.HTTPServer(('127.0.0.1',8099),H).serve_forever()
