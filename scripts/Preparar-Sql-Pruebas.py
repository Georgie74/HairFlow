"""Extrae solo DDL y catálogos técnicos; no conecta a MariaDB."""
from pathlib import Path
import re
root=Path(__file__).resolve().parent.parent
sql=(root/'docs/bddtproyMod2.sql').read_text(encoding='utf-8-sig')
tables=re.findall(r'CREATE TABLE `[^`]+` \(.*?;|CREATE TABLE `[^`]+`.*?;',sql,re.S)
alters=re.findall(r'ALTER TABLE `[^`]+`.*?;',sql,re.S)
triggers=re.findall(r'CREATE TRIGGER .*?END\s*\$\$',sql,re.S)
seeds=re.findall(r'INSERT INTO `(?:roles|permisos|rolpermisos)`.*?;',sql,re.S)
assert len(tables)==32 and len(triggers)==10 and len(seeds)==3
parts=['-- SOLO PRUEBAS. Crear/importar únicamente tras autorización.','SET NAMES utf8mb4;']+tables+alters+seeds+['DELIMITER $$']+triggers+['DELIMITER ;']
content='\n\n'.join(parts)+'\n'
assert not re.search(r'\b(?:DROP|TRUNCATE|USE|CREATE DATABASE)\b',content,re.I)
assert set(re.findall(r'INSERT INTO `([^`]+)`',content))=={'roles','permisos','rolpermisos'}
target=root/'docs/hairflow-tests-estructura.sql'
target.write_text(content,encoding='utf-8')
print('SQL aislado preparado: 32 tablas, 10 triggers y 3 catálogos técnicos. Sin conexión ni datos personales.')
