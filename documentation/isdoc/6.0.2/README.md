# ISDOC 6.0.2 schema

Official XML schema and Schematron rules of the Czech e-invoice ISDOC, version 6.0.2, from https://isdoc.cz
(`/dist/isdoc-schema-6.0.2-20220323.zip`, files `xsd/isdoc-invoice-6.0.2.xsd` and `sch/isdoc-6.0.2.sch`).

The Schematron file is unchanged. As published, two of its XPath tests do not compile with XSLT 2.0 processors: one says `satisfied` instead of `satisfies`, one has a stray `)` before `satisfies`. Fix both before compiling it.
