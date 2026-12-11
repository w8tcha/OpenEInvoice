# KSeF FA(3) schema

Official XML schema of the Polish structured invoice FA(3) (Krajowy System e-Faktur), downloaded from the
Central Repository of Electronic Document Templates (crd.gov.pl):

- `schemat.xsd`: http://crd.gov.pl/wzor/2025/06/25/13775/schemat.xsd
- `StrukturyDanych_v10-0E.xsd`, `ElementarneTypyDanych_v10-0E.xsd`, `KodyKrajow_v10-0E.xsd`:
  http://crd.gov.pl/xml/schematy/dziedzinowe/mf/2022/01/05/eD/DefinicjeTypy/

The `schemaLocation` attributes were changed to the local file names so the tests can validate offline.
