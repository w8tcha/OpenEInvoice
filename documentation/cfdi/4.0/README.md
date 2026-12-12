# CFDI 4.0

Schemas of the Mexican e-invoice CFDI 4.0 (Comprobante Fiscal Digital por Internet) of the Mexican tax administration SAT
(http://www.sat.gob.mx/sitio_internet/cfd/), in the folder layout of the SAT server so that the relative imports work:

- `xsd/4/cfdv40.xsd`: the CFDI 4.0 schema
- `xsd/catalogos/catCFDI.xsd`: the SAT catalogues (product keys, units, tax regimes, ...)
- `xsd/tipoDatos/tdCFDI/tdCFDI.xsd`: the SAT data types
- `xsd/TimbreFiscalDigital/TimbreFiscalDigitalv11.xsd`: the stamp of the certification provider (PAC)
- `xsd/Pagos/Pagos20.xsd` and `xsd/catalogos/Pagos/catPagos.xsd`: the payment supplement (Complemento para recepción de pagos 2.0)
  of payment receipts (CFDI of type P)

The SAT server did not answer automated downloads, so the files were taken unchanged from the mirror of the SAT resources
at https://github.com/phpcfdi/resources-sat-xml.

`samples/cfdi40-valid.xml` is a signed and stamped CFDI 4.0 with the SAT test taxpayer EKU9003173C9 from the test assets
of CfdiUtils (https://github.com/eclipxe13/CfdiUtils, `tests/assets/cfdi40-valid.xml`),
Copyright (c) 2016 - 2026 Carlos C Soto, MIT License.
