# GST e-invoice (India)

The Indian GST e-invoice is a JSON document according to schema INV-01 version 1.1 (notified in Form GST INV-01, CBIC
notifications 60/2020 and following), uploaded to an Invoice Registration Portal (IRP). The official schema, sample JSON files and the
validations are published by NIC at https://einv-apisandbox.nic.in, which was not reachable for this implementation.

The output was checked against the copy of the JSON schema 1.1 in https://github.com/IamRamgarhia/Free-GST-Billing-Software
(`scripts/einvoice-schema-1.1.json`, MIT licence). It is not kept here, as it is no official artefact; the tests check the JSON structure.
