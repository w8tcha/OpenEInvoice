# Electronic invoice ESF (Kazakhstan)

VAT payers in Kazakhstan issue electronic invoices (ESF) in the information system ESF of the State Revenue Committee, https://esf.gov.kz.

The writer and reader follow the XSD schemas (InvoiceContainer.xsd, InvoiceV2.xsd, abstractInvoice.xsd) and the XML templates of the official
ESF SDK, https://kgd.gov.kz/sites/default/files/ftpdata/ESF/esf-sdk-2025.zip. The output validates against these schemas and the templates
are read and rewritten to the same values. No files of the SDK are part of this repository.
