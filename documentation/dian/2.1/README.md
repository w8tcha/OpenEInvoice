# DIAN electronic invoice (Colombia)

The Colombian electronic invoice of DIAN (Dirección de Impuestos y Aduanas Nacionales) is a UBL 2.1 document with the DIAN extensions
(namespace `dian:gov:co:facturaelectronica:Structures-2-1`), specified in the technical annex 1.9 (Anexo Técnico de Factura Electrónica
de Venta, adopted by Resolución 000165 of 2023), published at https://www.dian.gov.co.

No official DIAN schema or validation artefact was available for this implementation, so none are kept here. The tests validate the output
against the UBL 2.1 schemas in `documentation/oioubl/2.1/xsd` (the extension content is validated laxly) and check the CUFE calculation
against the example of the technical annex.
