import bpy,numpy as np,sys
N=33; bpy.ops.wm.read_factory_settings(use_empty=True); s=bpy.context.scene; s.view_settings.view_transform='AgX'; s.view_settings.look='AgX - Medium High Contrast'; s.view_settings.exposure=0
t=np.linspace(0,1,N); lin=2**(t*15-11)-2**-11.; b,g,r=np.meshgrid(lin,lin,lin,indexing='ij'); px=np.ones((N*N,N,4),np.float32); px[...,0]=r.reshape(N*N,N); px[...,1]=g.reshape(N*N,N); px[...,2]=b.reshape(N*N,N)
i=bpy.data.images.new('l',N,N*N,float_buffer=True,alpha=False); i.colorspace_settings.name='Linear Rec.709'; i.pixels.foreach_set(px.ravel()); s.render.image_settings.file_format='PNG'; s.render.image_settings.color_depth='16'; i.save_render(sys.argv[1],scene=s)
