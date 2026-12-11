# DTE (Chile)

Chilean businesses issue their invoices as electronic tax documents (DTE) of the Servicio de Impuestos Internos (SII).
The SII publishes the XML schemas (DTE_v10, SiiTypes_v10, EnvioDTE_v10) at
https://www.sii.cl/servicios_online/3532-formato_xml-3811.html (download https://www.sii.cl/factura_electronica/factura_mercado/schema_dte.zip,
version of 2026-02-06).

The writer was checked against these schemas, except for the electronic stamp (TED) and the signature, and real DTEs from the
tests of the MIT-licensed https://github.com/cordada/lib-cl-sii-python were read and rewritten. No SII files are part of this repository.
