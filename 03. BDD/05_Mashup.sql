/*
Empresa        :  EurekaBank
Software       :  Sistema de Cuentas de Ahorro
DBMS           :  SQL Server (Amazon RDS, AWS)
Base de Datos  :  EUREKABANK_REST
Script         :  05 - Mashup: agencias con coordenadas, comercios, codigos QR y pagos QR
Proyecto       :  EurekaBank RESTful .NET con BDD en la nube (AWS) - ESPE Arquitectura de Software - GR01

Ampliacion del taller "Mashups EurekaBank" del Ing. Campana:
  - Agencia: agencias del banco con latitud y longitud (mapa Leaflet + rutas OSRM).
  - Establecimiento: comercio que recibe pagos; tiene una cuenta receptora en EurekaBank.
  - CodigoQR: token UUID del comercio. El QR NO lleva numero de cuenta, saldo ni claves:
    solo "EUREKABANK|PAY|<token>"; el token por si solo no autoriza ningun pago.
  - Pago: cada pago QR (debito al cliente 011 y credito al comercio 012 en una transaccion).
Los datos de agencias y comercios son ilustrativos.
*/

USE EUREKABANK_REST;
SET NOCOUNT ON;
GO

-- =============================================
-- Tablas
-- =============================================

CREATE TABLE Agencia (
	chr_agencodigo       CHAR(4) NOT NULL,
	vch_agennombre       VARCHAR(100) NOT NULL,
	vch_agendireccion    VARCHAR(200) NOT NULL,
	vch_agenciudad       VARCHAR(80) NOT NULL,
	vch_agenprovincia    VARCHAR(80) NOT NULL,
	vch_agentelefono     VARCHAR(20) NULL,
	vch_agencorreo       VARCHAR(120) NULL,
	dec_agenlatitud      DECIMAL(10,7) NOT NULL,
	dec_agenlongitud     DECIMAL(10,7) NOT NULL,
	vch_agenhorario      VARCHAR(150) NULL,
	vch_agenservicios    VARCHAR(500) NULL,
	vch_agenestado       VARCHAR(10) DEFAULT 'ACTIVA' NOT NULL,
	CONSTRAINT PK_Agencia PRIMARY KEY (chr_agencodigo),
	CONSTRAINT chk_agencia_estado CHECK (vch_agenestado IN ('ACTIVA', 'INACTIVA')),
	CONSTRAINT chk_agencia_latitud CHECK (dec_agenlatitud BETWEEN -90 AND 90),
	CONSTRAINT chk_agencia_longitud CHECK (dec_agenlongitud BETWEEN -180 AND 180)
);
GO

CREATE TABLE Establecimiento (
	chr_estacodigo       CHAR(4) NOT NULL,
	vch_estanombre       VARCHAR(120) NOT NULL,
	chr_estaruc          CHAR(13) NOT NULL,
	vch_estadireccion    VARCHAR(200) NULL,
	vch_estatelefono     VARCHAR(20) NULL,
	vch_estacorreo       VARCHAR(120) NULL,
	chr_cuencodigo       CHAR(8) NOT NULL,
	vch_estaestado       VARCHAR(10) DEFAULT 'ACTIVO' NOT NULL,
	dtt_estafecharegistro DATETIME NOT NULL,
	CONSTRAINT PK_Establecimiento PRIMARY KEY (chr_estacodigo),
	CONSTRAINT U_Establecimiento_ruc UNIQUE (chr_estaruc),
	CONSTRAINT U_Establecimiento_cuenta UNIQUE (chr_cuencodigo),
	CONSTRAINT chk_establecimiento_estado CHECK (vch_estaestado IN ('ACTIVO', 'INACTIVO')),
	CONSTRAINT fk_establecimiento_cuenta FOREIGN KEY (chr_cuencodigo) REFERENCES Cuenta (chr_cuencodigo)
);
GO

CREATE TABLE CodigoQR (
	int_qrcodigo         INTEGER IDENTITY(1,1) NOT NULL,
	chr_estacodigo       CHAR(4) NOT NULL,
	chr_qrtoken          CHAR(36) NOT NULL,
	vch_qrestado         VARCHAR(10) DEFAULT 'ACTIVO' NOT NULL,
	dtt_qrfechacreacion  DATETIME NOT NULL,
	dtt_qrfechaexpiracion DATETIME NULL,
	CONSTRAINT PK_CodigoQR PRIMARY KEY (int_qrcodigo),
	CONSTRAINT U_CodigoQR_token UNIQUE (chr_qrtoken),
	CONSTRAINT chk_codigoqr_estado CHECK (vch_qrestado IN ('ACTIVO', 'INACTIVO')),
	CONSTRAINT fk_codigoqr_establecimiento FOREIGN KEY (chr_estacodigo) REFERENCES Establecimiento (chr_estacodigo)
);
GO

CREATE TABLE Pago (
	int_pagocodigo       INTEGER IDENTITY(1,1) NOT NULL,
	vch_pagoreferencia   VARCHAR(20) NOT NULL,
	chr_cuencodigo       CHAR(8) NOT NULL,
	chr_estacodigo       CHAR(4) NOT NULL,
	int_qrcodigo         INTEGER NOT NULL,
	chr_emplcodigo       CHAR(4) NOT NULL,
	dec_pagoimporte      MONEY NOT NULL,
	chr_pagomoneda       CHAR(3) DEFAULT 'USD' NOT NULL,
	vch_pagoestado       VARCHAR(10) DEFAULT 'APROBADO' NOT NULL,
	vch_pagoclave        VARCHAR(64) NOT NULL,
	int_movinumero       INTEGER NOT NULL,
	dtt_pagofecha        DATETIME NOT NULL,
	CONSTRAINT PK_Pago PRIMARY KEY (int_pagocodigo),
	CONSTRAINT U_Pago_referencia UNIQUE (vch_pagoreferencia),
	-- Clave de idempotencia: si el cliente reenvia el mismo pago (doble clic, reintento) no se cobra dos veces.
	CONSTRAINT U_Pago_clave UNIQUE (vch_pagoclave),
	CONSTRAINT chk_pago_importe CHECK (dec_pagoimporte > 0),
	CONSTRAINT chk_pago_estado CHECK (vch_pagoestado IN ('APROBADO', 'ANULADO')),
	CONSTRAINT fk_pago_cuenta FOREIGN KEY (chr_cuencodigo) REFERENCES Cuenta (chr_cuencodigo),
	CONSTRAINT fk_pago_establecimiento FOREIGN KEY (chr_estacodigo) REFERENCES Establecimiento (chr_estacodigo),
	CONSTRAINT fk_pago_codigoqr FOREIGN KEY (int_qrcodigo) REFERENCES CodigoQR (int_qrcodigo),
	CONSTRAINT fk_pago_empleado FOREIGN KEY (chr_emplcodigo) REFERENCES Empleado (chr_emplcodigo)
);
GO

-- =============================================
-- Datos
-- =============================================

-- Tipos de movimiento del pago QR
insert into TipoMovimiento values( '011', 'Pago QR', 'SALIDA', 'ACTIVO' );
insert into TipoMovimiento values( '012', 'Cobro QR', 'INGRESO', 'ACTIVO' );
UPDATE Contador SET int_contitem = 12 WHERE vch_conttabla = 'TipoMovimiento';

-- Agencias (coordenadas aproximadas en Quito y el Valle de los Chillos; datos ilustrativos)
insert into Agencia values( 'A001', 'EurekaBank Matriz Quito', 'Av. 10 de Agosto y Av. Colon', 'Quito', 'Pichincha', '02-2550-100', 'matriz@eurekabank.ec', -0.2006200, -78.4954300, 'Lunes a viernes 08:30-17:00; sabados 09:00-13:00', 'Cajas, depositos, retiros, transferencias, apertura de cuentas, asesoria', 'ACTIVA' );
insert into Agencia values( 'A002', 'EurekaBank Quito Norte', 'Av. Amazonas y Av. Naciones Unidas', 'Quito', 'Pichincha', '02-2550-200', 'norte@eurekabank.ec', -0.1762800, -78.4845700, 'Lunes a viernes 09:00-18:00', 'Cajas, depositos, retiros, cajero automatico', 'ACTIVA' );
insert into Agencia values( 'A003', 'EurekaBank ESPE Sangolqui', 'Av. General Ruminahui s/n, campus ESPE', 'Sangolqui', 'Pichincha', '02-2550-300', 'espe@eurekabank.ec', -0.3123600, -78.4446700, 'Lunes a viernes 08:00-16:00', 'Cajas, depositos, retiros, pagos QR estudiantiles', 'ACTIVA' );
insert into Agencia values( 'A004', 'EurekaBank San Rafael', 'Av. Ilalo y Av. San Luis', 'Sangolqui', 'Pichincha', '02-2550-400', 'sanrafael@eurekabank.ec', -0.3006400, -78.4570600, 'Lunes a sabado 09:00-19:00', 'Cajas, depositos, retiros, transferencias, cajero automatico', 'ACTIVA' );
insert into Agencia values( 'A005', 'EurekaBank Quitumbe', 'Av. Condor Nan y Av. Mariscal Sucre', 'Quito', 'Pichincha', '02-2550-500', 'sur@eurekabank.ec', -0.2948200, -78.5466400, 'Lunes a viernes 09:00-17:00', 'Cajas, depositos, retiros', 'ACTIVA' );
insert into Agencia values( 'A006', 'EurekaBank Cumbaya', 'Av. Interoceanica y Calle Francisco de Orellana', 'Cumbaya', 'Pichincha', '02-2550-600', 'cumbaya@eurekabank.ec', -0.2015600, -78.4335100, 'Lunes a viernes 09:00-17:30', 'Cajas, depositos, retiros, asesoria de inversiones', 'ACTIVA' );

-- Titulares comerciales y sus cuentas receptoras (en dolares, abiertas por monster)
insert into cliente values( '00021', 'TUMONSTER', 'S.A.', 'SUPERMERCADO', '17900001', 'SANGOLQUI', 'AV. GENERAL ENRIQUEZ', '02-233-4455', 'ventas@tumonster.ec' );
insert into cliente values( '00022', 'MONSTERS INC', 'CIA. LTDA.', 'FARMACIA', '17900002', 'QUITO', 'AV. AMAZONAS', '02-244-5566', 'farmacia@monstersinc.ec' );
insert into cliente values( '00023', 'BOO', 'S.A.S.', 'CAFETERIA', '17900003', 'SANGOLQUI', 'CAMPUS ESPE', '02-255-6677', 'hola@cafeteriaboo.ec' );
UPDATE Contador SET int_contitem = 24 WHERE vch_conttabla = 'Cliente';

insert into cuenta values('00900001','01','001','0012','00021',0,'20261201','ACTIVO',1,'123456');
insert into cuenta values('00900002','01','001','0012','00022',0,'20261201','ACTIVO',1,'123456');
insert into cuenta values('00900003','01','001','0012','00023',0,'20261201','ACTIVO',1,'123456');
insert into movimiento values('00900001',1,'20261201','0012','001',0,null);
insert into movimiento values('00900002',1,'20261201','0012','001',0,null);
insert into movimiento values('00900003',1,'20261201','0012','001',0,null);

insert into Establecimiento values( 'E001', 'Supermercado TuMonster', '1790000001001', 'Av. General Enriquez, Sangolqui', '02-233-4455', 'ventas@tumonster.ec', '00900001', 'ACTIVO', '20261201' );
insert into Establecimiento values( 'E002', 'Farmacia Monsters Inc.', '1790000002001', 'Av. Amazonas N24, Quito', '02-244-5566', 'farmacia@monstersinc.ec', '00900002', 'ACTIVO', '20261201' );
insert into Establecimiento values( 'E003', 'Cafeteria Boo', '1790000003001', 'Campus ESPE, Sangolqui', '02-255-6677', 'hola@cafeteriaboo.ec', '00900003', 'ACTIVO', '20261201' );

-- Tokens fijos: el QR impreso del comercio sigue valiendo aunque se vuelva a crear la base.
insert into CodigoQR (chr_estacodigo, chr_qrtoken, vch_qrestado, dtt_qrfechacreacion) values( 'E001', 'a3f15d8e-9a21-4e72-8d51-3c7f6b2a91d0', 'ACTIVO', '20261201' );
insert into CodigoQR (chr_estacodigo, chr_qrtoken, vch_qrestado, dtt_qrfechacreacion) values( 'E002', '5b7c2e10-4d3a-4f8b-9c61-2e8a7d3f5b14', 'ACTIVO', '20261201' );
insert into CodigoQR (chr_estacodigo, chr_qrtoken, vch_qrestado, dtt_qrfechacreacion) values( 'E003', 'c91e4a77-1b2d-4c5e-8f90-6a3b2d1e7c48', 'ACTIVO', '20261201' );
GO

PRINT 'Mashup listo: 6 agencias, 3 comercios con su QR y la tabla Pago.';
GO
