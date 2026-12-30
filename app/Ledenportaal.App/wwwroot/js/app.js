// What can't be done from C#. The C# side of this is Services/Browser.cs.

const widthObservers = new WeakMap();

window.portal = {
    showDialog(dialog) {
        dialog.showModal();
        // On a phone, jumping into a field would open the keyboard before you have seen the form.
        if (matchMedia('(pointer: fine)').matches)
            dialog.querySelector('input:not([type=checkbox]), select, textarea')?.focus();
    },

    showActiveTab() {
        document.querySelector('.tabs .active')?.scrollIntoView({ inline: 'center', block: 'nearest' });
    },

    watchWidth(element, listener) {
        // In the next frame, because drawing the chart changes its height, which the observer would notice again.
        const observer = new ResizeObserver(([entry]) => requestAnimationFrame(() => listener.invokeMethodAsync('WidthChanged', entry.contentRect.width)));
        observer.observe(element);
        widthObservers.set(element, observer);
    },

    stopWatching(element) {
        widthObservers.get(element)?.disconnect();
    },

    createFileUrl(content, type) {
        return URL.createObjectURL(new Blob([content], { type }));
    },

    download(url, fileName) {
        const link = document.createElement('a');
        link.href = url;
        link.download = fileName;
        document.body.append(link);
        link.click();
        link.remove();
    },

    openMail(recipients, subject, body) {
        // Outlook on Windows wants a semicolon between addresses, all other mail programs a comma.
        const separator = navigator.userAgent.includes('Windows') ? ';' : ',';
        const to = recipients.map(address => encodeURIComponent(address).replace('%40', '@')).join(separator);
        const text = encodeURIComponent(body.replace(/\r?\n/g, '\r\n'));
        location.href = `mailto:${to}?subject=${encodeURIComponent(subject)}&body=${text}`;
    },

    async copy(text) {
        try {
            await navigator.clipboard.writeText(text);
            return true;
        } catch {
            return false;  // the browser only allows this over HTTPS
        }
    },

    canShareFiles() {
        return navigator.canShare?.({ files: [new File([], 'rapport.pdf', { type: 'application/pdf' })] }) ?? false;
    },

    async shareFile(url, fileName, title) {
        const content = await (await fetch(url)).blob();
        try {
            await navigator.share({ title, files: [new File([content], fileName, { type: 'application/pdf' })] });
        } catch (error) {
            if (error.name !== 'AbortError') throw error;  // closing the share menu isn't a problem
        }
    },
};

Blazor.start({ applicationCulture: 'nl-BE' });
