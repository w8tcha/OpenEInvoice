# NF-e 4.00

Schemas of the Brazilian electronic invoice NF-e 4.00 (Nota Fiscal Eletrônica, model 55) of the Portal da Nota Fiscal Eletrônica
(https://www.nfe.fazenda.gov.br), package PL_010 v1.30 (with the changes of the tax reform, technical note 2025.002):

- `nfe_v4.00.xsd` with `leiauteNFe_v4.00.xsd`, `tiposBasico_v4.00.xsd`, `DFeTiposBasicos_v1.00.xsd` and `xmldsig-core-schema_v1.01.xsd`: the NF-e
- `procNFe_v4.00.xsd`: the authorised NF-e with protocol (`nfeProc`)

The files were taken unchanged from the copy of the official packages in https://github.com/nfephp-org/sped-nfe (`schemes/PL_010_V1.30`).
The schema requires the signature (`ds:Signature`); the tests add a placeholder signature before validating.
