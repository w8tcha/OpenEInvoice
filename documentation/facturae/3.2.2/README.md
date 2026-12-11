# Facturae 3.2.2 schema

Official XML schema of the Spanish e-invoice Facturae, version 3.2.2, downloaded from https://www.facturae.gob.es
(`/content/dam/facturae/formato/versiones/Facturaev3_2_2.xml`, the schema despite its file extension).
`xmldsig-core-schema.xsd` is the W3C XML Signature schema it imports.

The `schemaLocation` of the import was changed to the local file name so the tests can validate offline.
