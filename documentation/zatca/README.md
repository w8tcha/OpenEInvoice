# ZATCA electronic invoice (Saudi Arabia)

The Saudi electronic invoice (FATOORA) of the Zakat, Tax and Customs Authority (ZATCA) is a UBL 2.1 invoice according to the
ZATCA Electronic Invoice XML Implementation Standard and the Security Features Implementation Standard, published at
https://zatca.gov.sa/en/E-Invoicing/SystemsDevelopers.

The tests validate the output against the UBL 2.1 schemas in `documentation/oioubl/2.1/xsd`. The validation rules of the ZATCA SDK
(`20210819_ZATCA_E-invoice_Validation_Rules.xsl` and `CEN-EN16931-UBL.xsl`) are licensed under the LGPL and are not kept here; the
output was checked with the rules of SDK 3.4.6 as redistributed in https://github.com/phax/phive-rules (`phive-rules-zatca`).
