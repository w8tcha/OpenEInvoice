# FatturaPA 1.2.4 schema

Official XML schema of the Italian e-invoice FatturaPA, version 1.2.4, downloaded from https://www.fatturapa.gov.it
(`/export/documenti/fatturapa/v1.5/Schema_VFPR12_v1.2.4.xsd`; the schema for public administrations,
`Schema_VFPA12_v1.2.4.xsd`, is identical). `xmldsig-core-schema.xsd` is the W3C XML Signature schema it imports,
from https://www.w3.org/TR/2002/REC-xmldsig-core-20020212/xmldsig-core-schema.xsd.

The `schemaLocation` of the import was changed to the local file name so the tests can validate offline.
