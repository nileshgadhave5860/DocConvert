import React, { useEffect, useMemo, useState } from 'react';
import { createRoot } from 'react-dom/client';
import {
  ArrowDownUp, ArrowRight, ArrowUpRight, BadgeCheck, Braces, ChevronDown,
  FileArchive, FileCheck2, FileImage, FileLock2, FileOutput,
  FilePlus2, FileScan, FileSpreadsheet, FileText, Files, Grid2X2, Highlighter,
  Image, Languages, Layers2, LockKeyholeOpen, Menu, Minimize2, PenLine,
  RotateCw, Scissors, Search, ShieldCheck, Sparkles, Stamp, X,
} from 'lucide-react';
import JpgToPdfPage from './pages/JpgToPdf/JpgToPdfPage';
import JpgToPdfOptionsPage from './pages/JpgToPdf/JpgToPdfOptionsPage';
import PdfDownloadPage from './pages/JpgToPdf/PdfDownloadPage';
import PdfToJpgPage from './pages/pdftojpg/PdfToJpgPage';
import WordToPdfPage from './pages/WordToPdf/WordToPdfPage';
import PdfToWordPage from './pages/PdfToWord/PdfToWordPage';
import DocumentConversionPage from './pages/DocumentConversionPage';
import { additionalConversions } from './pages/additionalConversions';
import PdfOperationsPage from './pages/PdfOperationsPage';
import PdfSecurityPage from './pages/PdfSecurityPage';
import PdfOptimizePage from './pages/PdfOptimizePage';
import './styles.css';

const categories = ['All tools', 'Organize', 'Optimize', 'Convert', 'Edit', 'Security'];
const pdfOperationPaths = { '/merge_pdf': 'merge', '/split_pdf': 'split', '/rotate_pdf': 'rotate', '/organize-pdf': 'organize' };
const pdfSecurityPaths = { '/protect-pdf': 'protect', '/unlock_pdf': 'unlock' };
const pdfOptimizePaths = { '/compress_pdf': 'compress', '/repair-pdf': 'repair', '/ocr-pdf': 'ocr' };

const tools = [
  { name: 'Merge PDF', description: 'Bring multiple PDFs together into one organized file.', category: 'Organize', icon: Files, color: 'coral', path: 'merge_pdf', popular: true },
  { name: 'Split PDF', description: 'Separate pages or extract the ones you need.', category: 'Organize', icon: Scissors, color: 'coral', path: 'split_pdf', popular: true },
  { name: 'Compress PDF', description: 'Make your PDFs smaller without losing quality.', category: 'Optimize', icon: Minimize2, color: 'green', path: 'compress_pdf', popular: true },
  { name: 'PDF to Word', description: 'Convert PDF pages into a Word document with page images.', category: 'Convert', icon: FileText, color: 'blue', path: 'pdf_to_word' },
  { name: 'PDF to PowerPoint', description: 'Create slides with non-editable PDF page images.', category: 'Convert', icon: FileOutput, color: 'orange', path: 'pdf_to_powerpoint' },
  { name: 'PDF to Excel', description: 'Extract detected PDF tables into editable sheets.', category: 'Convert', icon: FileSpreadsheet, color: 'green', path: 'pdf_to_excel' },
  { name: 'Word to PDF', description: 'Create a PDF from your Word documents.', category: 'Convert', icon: FilePlus2, color: 'blue', path: 'word_to_pdf' },
  { name: 'PowerPoint to PDF', description: 'Turn presentations into easy-to-share PDFs.', category: 'Convert', icon: Layers2, color: 'orange', path: 'powerpoint_to_pdf' },
  { name: 'Excel to PDF', description: 'Convert spreadsheets into polished PDF files.', category: 'Convert', icon: FileSpreadsheet, color: 'green', path: 'excel_to_pdf' },
  { name: 'Edit PDF', description: 'Add text, shapes, and notes to your document.', category: 'Edit', icon: PenLine, color: 'purple', path: 'edit-pdf' },
  { name: 'PDF to images', description: 'Save PDF pages as PNG images in a ZIP.', category: 'Convert', icon: FileImage, color: 'yellow', path: 'pdf_to_jpg' },
  { name: 'JPG to PDF', description: 'Turn your images into a single PDF file.', category: 'Convert', icon: Image, color: 'yellow', path: 'jpg_to_pdf' },
  { name: 'Sign PDF', description: 'Add your signature to documents in moments.', category: 'Security', icon: FileCheck2, color: 'purple', path: 'sign-pdf' },
  { name: 'Watermark PDF', description: 'Add a text or image watermark to your pages.', category: 'Edit', icon: Stamp, color: 'purple', path: 'pdf_add_watermark' },
  { name: 'Rotate PDF', description: 'Rotate pages to get the perfect orientation.', category: 'Organize', icon: RotateCw, color: 'coral', path: 'rotate_pdf' },
  { name: 'Unlock PDF', description: 'Remove password restrictions from your PDF.', category: 'Security', icon: LockKeyholeOpen, color: 'yellow', path: 'unlock_pdf' },
  { name: 'Protect PDF', description: 'Keep your documents protected with a password.', category: 'Security', icon: FileLock2, color: 'yellow', path: 'protect-pdf' },
  { name: 'Organize PDF', description: 'Rearrange, add, or remove pages with ease.', category: 'Organize', icon: ArrowDownUp, color: 'coral', path: 'organize-pdf' },
  { name: 'Repair PDF', description: 'Try to recover content from damaged PDF files.', category: 'Optimize', icon: FileArchive, color: 'green', path: 'repair-pdf' },
  { name: 'OCR PDF', description: 'Make scanned documents searchable and selectable.', category: 'Optimize', icon: FileScan, color: 'green', path: 'ocr-pdf' },
  { name: 'Redact PDF', description: 'Permanently hide sensitive information.', category: 'Security', icon: Highlighter, color: 'yellow', path: 'redact-pdf' },
  { name: 'Summarize PDF', description: 'Get the key ideas from a document, faster.', category: 'AI tools', icon: Sparkles, color: 'purple', path: 'pdf-summarize', isNew: true },
  { name: 'Translate PDF', description: 'Take your documents across language barriers.', category: 'AI tools', icon: Languages, color: 'blue', path: 'translate-pdf', isNew: true },
  { name: 'PDF to Markdown', description: 'Extract selectable PDF text into Markdown.', category: 'Convert', icon: Braces, color: 'blue', path: 'pdf-to-markdown', isNew: true },
];

function App() {
  const [pathname, setPathname] = useState(window.location.pathname);
  const [upload, setUpload] = useState(null);
  const [conversion, setConversion] = useState({ id: null, phase: 'idle', percentage: 0 });
  const [downloadShown, setDownloadShown] = useState(false);
  const isJpgPage = ['/jpg_to_pdf', '/jpg_to_pdf/options', '/jpg_to_pdf/download'].includes(pathname);
  const isPdfToImagesPage = pathname === '/pdf_to_jpg';
  const isWordToPdfPage = pathname === '/word_to_pdf';
  const isPdfToWordPage = pathname === '/pdf_to_word';
  const additionalConversion = additionalConversions[pathname];
  const pdfOperation = pdfOperationPaths[pathname];
  const pdfSecurity = pdfSecurityPaths[pathname];
  const pdfOptimize = pdfOptimizePaths[pathname];
  const isToolPage = isJpgPage || isPdfToImagesPage || isWordToPdfPage || isPdfToWordPage || !!additionalConversion || !!pdfOperation || !!pdfSecurity || !!pdfOptimize;
  const requestedCategory = new URLSearchParams(window.location.search).get('category');
  const [category, setCategory] = useState(categories.includes(requestedCategory) ? requestedCategory : 'All tools');
  const [query, setQuery] = useState('');
  const [menuOpen, setMenuOpen] = useState(false);

  useEffect(() => {
    const handleNavigation = () => setPathname(window.location.pathname);
    window.addEventListener('popstate', handleNavigation);
    return () => window.removeEventListener('popstate', handleNavigation);
  }, []);

  useEffect(() => {
    if (pathname !== '/jpg_to_pdf/options' || conversion.phase !== 'completed' || downloadShown) return;
    setDownloadShown(true);
    window.history.pushState(null, '', '/jpg_to_pdf/download');
    setPathname('/jpg_to_pdf/download');
    window.scrollTo(0, 0);
  }, [pathname, conversion.phase, downloadShown]);

  const filteredTools = useMemo(() => {
    const search = query.trim().toLowerCase();
    return tools.filter((tool) =>
      (category === 'All tools' || tool.category === category) &&
      `${tool.name} ${tool.description} ${tool.category}`.toLowerCase().includes(search),
    );
  }, [category, query]);

  function showTools(nextCategory = 'All tools') {
    if (isToolPage) {
      window.location.href = `/?category=${encodeURIComponent(nextCategory)}#tools`;
      return;
    }
    setCategory(nextCategory);
    setMenuOpen(false);
    document.getElementById('tools')?.scrollIntoView({ behavior: 'smooth' });
  }

  function showUploadOptions(files, id) {
    setUpload({ files, id });
    setConversion({ id, phase: 'idle', percentage: 0 });
    setDownloadShown(false);
    window.history.pushState(null, '', '/jpg_to_pdf/options');
    setPathname('/jpg_to_pdf/options');
    window.scrollTo(0, 0);
  }

  function addUploadedImages(id, files) {
    setUpload((current) => current && current.id === id ? { ...current, files: [...current.files, ...files] } : current);
  }

  function navigateTo(path) {
    window.history.pushState(null, '', path);
    setPathname(path);
    window.scrollTo(0, 0);
  }

  return (
    <>
      <header className="header">
        <div className="nav-wrap">
          <a className="brand" href="/" aria-label="Paperkit home">
            <span className="brand-mark"><Layers2 size={20} strokeWidth={2.5} /></span>
            <span>paper<span className="brand-accent">kit</span><span className="brand-dot">.</span></span>
          </a>
          <nav className={`nav-links ${menuOpen ? 'is-open' : ''}`} aria-label="Main navigation">
            <button onClick={() => showTools()}>All tools <ChevronDown size={14} /></button>
            <button onClick={() => showTools('Organize')}>Organize PDF</button>
            <button onClick={() => showTools('Convert')}>Convert PDF</button>
            <button onClick={() => showTools('Edit')}>Edit PDF</button>
          </nav>
          <div className="nav-actions">
            <a className="nav-button" href={isToolPage ? '/#tools' : '#tools'} onClick={() => setMenuOpen(false)}>Explore tools <ArrowUpRight size={16} /></a>
            <button className="menu-toggle" onClick={() => setMenuOpen(!menuOpen)} aria-label={menuOpen ? 'Close menu' : 'Open menu'} aria-expanded={menuOpen}>
              {menuOpen ? <X size={23} /> : <Menu size={23} />}
            </button>
          </div>
        </div>
      </header>

      {pathname === '/jpg_to_pdf/download' ? <PdfDownloadPage upload={upload} conversion={conversion} onBack={() => navigateTo('/jpg_to_pdf/options')} /> : pathname === '/jpg_to_pdf/options' ? <JpgToPdfOptionsPage upload={upload} onImagesAdded={addUploadedImages} conversion={conversion} setConversion={setConversion} onDownload={() => navigateTo('/jpg_to_pdf/download')} /> : isJpgPage ? <JpgToPdfPage onUploaded={showUploadOptions} /> : isPdfToImagesPage ? <PdfToJpgPage /> : isWordToPdfPage ? <WordToPdfPage /> : isPdfToWordPage ? <PdfToWordPage /> : additionalConversion ? <DocumentConversionPage key={pathname} config={additionalConversion} /> : pdfOperation ? <PdfOperationsPage key={pathname} operation={pdfOperation} /> : pdfSecurity ? <PdfSecurityPage key={pathname} action={pdfSecurity} /> : pdfOptimize ? <PdfOptimizePage key={pathname} action={pdfOptimize} /> : <><main id="top">
        <section className="hero">
          <div className="hero-orb hero-orb-one" />
          <div className="hero-orb hero-orb-two" />
          <div className="hero-content">
            <div className="eyebrow"><span className="eyebrow-dot" /> YOUR DOCUMENTS, MADE SIMPLE</div>
            <h1>All things PDF.<br /><span>One happy place.</span></h1>
            <p>Less busywork, more getting things done. Meet your new favorite way to work with documents.</p>
            <div className="search-wrap">
              <Search size={20} aria-hidden="true" />
              <input value={query} onChange={(event) => setQuery(event.target.value)} placeholder="What would you like to do?" aria-label="Search PDF tools" />
              {query ? <button className="clear-search" onClick={() => setQuery('')} aria-label="Clear search"><X size={17} /></button> : <span className="search-hint">Search tools</span>}
            </div>
            <div className="hero-note"><ShieldCheck size={15} /> Simple to use <span /> <BadgeCheck size={15} /> Tools for every task</div>
          </div>
          <div className="floating-doc doc-left" aria-hidden="true"><div className="doc-icon coral"><Files size={24} /></div><div className="doc-line long" /><div className="doc-line" /><div className="doc-line short" /></div>
          <div className="floating-doc doc-right" aria-hidden="true"><div className="doc-icon blue"><FileText size={24} /></div><div className="doc-line long" /><div className="doc-line" /><div className="doc-line short" /></div>
          <span className="hero-sparkle sparkle-one" aria-hidden="true">✦</span>
          <span className="hero-sparkle sparkle-two" aria-hidden="true">✳</span>
        </section>

        <section className="tools-section" id="tools">
          <div className="section-heading">
            <div><div className="section-kicker"><span /> THE TOOLBOX</div><h2>Find your PDF tool</h2><p>Everything you need to keep your documents moving.</p></div>
            <div className="tool-count"><Grid2X2 size={16} /> {tools.length} tools, one place</div>
          </div>
          <div className="filters" aria-label="Filter tools by category">
            {categories.map((item) => <button key={item} className={category === item ? 'active' : ''} onClick={() => setCategory(item)} aria-pressed={category === item}>{item}</button>)}
          </div>
          <div className="results-heading"><div><span className="results-dot" /> {category === 'All tools' ? 'ALL PDF TOOLS' : category.toUpperCase()}</div><span>{filteredTools.length} {filteredTools.length === 1 ? 'tool' : 'tools'}</span></div>
          {filteredTools.length ? <div className="tool-grid">
            {filteredTools.map(({ name, description, icon: Icon, color, path, popular, isNew }) => {
              const isAvailable = ['jpg_to_pdf', 'pdf_to_jpg', 'word_to_pdf', 'pdf_to_word'].includes(path) || !!additionalConversions[`/${path}`] || !!pdfOperationPaths[`/${path}`] || !!pdfSecurityPaths[`/${path}`] || !!pdfOptimizePaths[`/${path}`];
              const Card = isAvailable ? 'a' : 'article';
              return <Card className="tool-card" key={name} {...(isAvailable ? { href: `/${path}` } : {})}>
                <div className="card-top"><div className={`tool-icon ${color}`}><Icon size={25} strokeWidth={1.8} /></div><ArrowUpRight className="card-arrow" size={18} /></div>
                <div className="card-title"><h3>{name}</h3>{isNew && <span className="new-badge">NEW</span>}{popular && <span className="popular-badge">POPULAR</span>}</div>
                <p>{description}</p>
                <span className="card-link">{isAvailable ? 'Open tool' : 'PDF tool'} <ArrowRight size={14} /></span>
              </Card>;
            })}
          </div> : <div className="empty-state"><Search size={24} /><h3>No tools found</h3><p>Try a different search or category.</p><button onClick={() => { setQuery(''); setCategory('All tools'); }}>Show all tools</button></div>}
          <p className="external-note">Available conversion tools are linked above. Other tools are design previews.</p>
        </section>
        <section className="bottom-banner"><div><span className="banner-icon"><Sparkles size={21} /></span><div><h2>A little more space for big ideas.</h2><p>Pick a tool and make your next document task feel effortless.</p></div></div><a href="#tools">Find a tool <ArrowRight size={17} /></a></section>
      </main>
      <footer><a className="brand footer-brand" href="#top"><span className="brand-mark"><Layers2 size={17} strokeWidth={2.5} /></span><span>paper<span className="brand-accent">kit</span><span className="brand-dot">.</span></span></a><p>Good work starts with a little less work.</p><span>Made for simpler document days ✳</span></footer></>}
    </>
  );
}

createRoot(document.getElementById('root')).render(<App />);
