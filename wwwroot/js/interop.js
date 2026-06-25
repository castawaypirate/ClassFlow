window.blurElement = (element) => {
    if (element instanceof HTMLElement) {
        element.blur();
    }
}; 

window._escListener = null;
window.addEscListener = function(dotNetHelper) {
    window.removeEscListener();
    window._escListener = function(e) {
        if (e.key === 'Escape') {
            dotNetHelper.invokeMethodAsync('OnEscPressed');
        }
    };
    window.addEventListener('keydown', window._escListener);
};

window.removeEscListener = function() {
    if (window._escListener) {
        window.removeEventListener('keydown', window._escListener);
        window._escListener = null;
    }
};

window.scrollSubjectIntoView = function(subjectIndex) {
    const subjectsContainer = document.querySelector('.subjects-container');
    if (!subjectsContainer) return;
    
    const subjectElements = subjectsContainer.querySelectorAll('.subject-solid');
    if (subjectIndex < 0 || subjectIndex >= subjectElements.length) return;
    
    const subjectElement = subjectElements[subjectIndex];
    const deleteChipWidth = 18 + 6; // chip width + right offset
    
    requestAnimationFrame(() => {
        const subjectRect = subjectElement.getBoundingClientRect();
        const containerRect = subjectsContainer.getBoundingClientRect();
        
        const chipRightEdge = subjectRect.right + deleteChipWidth;
        const containerRightEdge = containerRect.right;
        
        if (chipRightEdge > containerRightEdge) {
            const scrollAmount = chipRightEdge - containerRightEdge;
            const startScrollLeft = subjectsContainer.scrollLeft;
            
            const duration = 300;
            const startTime = performance.now();
            
            function animateScroll(currentTime) {
                const elapsed = currentTime - startTime;
                const progress = Math.min(elapsed / duration, 1);
                
                const easeOut = 1 - Math.pow(1 - progress, 3);
                
                const currentScrollLeft = startScrollLeft + (scrollAmount * easeOut);
                subjectsContainer.scrollLeft = currentScrollLeft;
                
                if (progress < 1) {
                    requestAnimationFrame(animateScroll);
                }
            }
            
            requestAnimationFrame(animateScroll);
        }
    });
}; 

// ── Heatmap year navigation ──────────────────────────────────────────
window.scrollToYear = (year) => {
    const section = document.getElementById(`year-${year}`);
    if (section) {
        section.scrollIntoView({ behavior: 'smooth', block: 'nearest', inline: 'start' });
    }
};
