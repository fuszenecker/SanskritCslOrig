# Binary-repackaging spec: the self-contained .NET single-file binary and the
# staged data are prepared by build-rpm.sh and passed in as %{stagedir}.
%global debug_package %{nil}
# Stripping or otherwise post-processing would corrupt the single-file bundle.
%global __os_install_post %{nil}
%global __strip /bin/true

Name:           sanskrit-dictionaries
Version:        %{pkgversion}
Release:        1
Summary:        Offline lookup in the Cologne Digital Sanskrit Dictionaries
License:        CC-BY-NC-SA-3.0 AND GPL-3.0-only AND CC-BY-4.0
URL:            https://github.com/sanskrit-lexicon/csl-orig
# The bundle embeds the .NET runtime: let RPM not scan it for dependencies.
AutoReqProv:    no
Requires:       glibc, libgcc, libstdc++

%description
The `ds` command searches the Cologne Digital Sanskrit Dictionaries
(Monier-Williams, Apte 1890, Böhtlingk, Śabdakalpadruma and many more)
completely offline. Input and output in SLP1, Harvard-Kyoto, ITRANS, IAST
or Devanagari; normalised matching, wildcards and "did you mean"
suggestions. The dictionary sources are included.

%install
cp -a %{stagedir}/. %{buildroot}/

%files
/usr/bin/ds
/usr/lib/sanskrit-dictionaries
/usr/share/sanskrit-dictionaries
%doc /usr/share/doc/sanskrit-dictionaries
